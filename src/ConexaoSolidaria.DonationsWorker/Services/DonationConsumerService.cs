using System.Text;
using System.Text.Json;
using ConexaoSolidaria.DonationsWorker.Data;
using ConexaoSolidaria.Shared.Domain;
using ConexaoSolidaria.Shared.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Prometheus;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace ConexaoSolidaria.DonationsWorker.Services;

public class DonationConsumerService : BackgroundService
{
    private static readonly Counter DonationsProcessedCounter = Metrics.CreateCounter(
        "conexao_solidaria_donations_processed_total",
        "Total de doações efetivamente processadas pelo Worker.");

    private static readonly Counter DonationsFailedCounter = Metrics.CreateCounter(
        "conexao_solidaria_donations_failed_total",
        "Total de erros durante o processamento de doações no Worker.");

    private static readonly Counter DonationsAmountCounter = Metrics.CreateCounter(
        "conexao_solidaria_donations_amount_brl_total",
        "Valor total acumulado em reais (BRL) processado pelo Worker.");

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DonationConsumerService> _logger;
    private IConnection? _connection;
    private IModel? _channel;

    public DonationConsumerService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<DonationConsumerService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Iniciando DonationsWorker (Consumer RabbitMQ)...");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                ConnectAndConsume(stoppingToken);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Não foi possível conectar ao RabbitMQ. Tentando novamente em 5 segundos...");
                CleanupRabbitMq();
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private void ConnectAndConsume(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _configuration["RabbitMQ:Host"] ?? "localhost",
            Port = int.TryParse(_configuration["RabbitMQ:Port"], out var port) ? port : 5672,
            UserName = _configuration["RabbitMQ:Username"] ?? "guest",
            Password = _configuration["RabbitMQ:Password"] ?? "guest",
            DispatchConsumersAsync = true,
            AutomaticRecoveryEnabled = true
        };

        _connection = factory.CreateConnection("ConexaoSolidaria.DonationsWorker.Consumer");
        _channel = _connection.CreateModel();

        _channel.ExchangeDeclare(
            exchange: MessagingConstants.ExchangeName,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false);

        _channel.QueueDeclare(
            queue: MessagingConstants.DonationsQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false);

        _channel.QueueBind(
            queue: MessagingConstants.DonationsQueueName,
            exchange: MessagingConstants.ExchangeName,
            routingKey: MessagingConstants.DonationsRoutingKey);

        _channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.Received += async (_, ea) =>
        {
            var body = ea.Body.ToArray();
            var json = Encoding.UTF8.GetString(body);

            try
            {
                var donationEvent = JsonSerializer.Deserialize<DoacaoRecebidaEvent>(json);
                if (donationEvent is null)
                {
                    _logger.LogWarning("Mensagem nula ou inválida recebida da fila: {Payload}", json);
                    _channel.BasicAck(ea.DeliveryTag, multiple: false);
                    return;
                }

                await ProcessDonationAsync(donationEvent, stoppingToken);
                _channel.BasicAck(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                DonationsFailedCounter.Inc();
                _logger.LogError(ex, "Erro ao processar mensagem de doação. Reenfileirando...");
                _channel.BasicNack(ea.DeliveryTag, multiple: false, requeue: true);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        };

        _channel.BasicConsume(
            queue: MessagingConstants.DonationsQueueName,
            autoAck: false,
            consumer: consumer);

        _logger.LogInformation("DonationsWorker conectado e escutando a fila '{Queue}'.", MessagingConstants.DonationsQueueName);
    }

    private async Task ProcessDonationAsync(DoacaoRecebidaEvent evt, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkerDbContext>();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();

        // Idempotência: evita processamento duplicado em caso de redelivery do broker
        var alreadyProcessed = await db.Donations.AnyAsync(d => d.EventoId == evt.EventoId, ct);
        if (alreadyProcessed)
        {
            _logger.LogInformation("Evento {EventoId} já processado anteriormente (idempotência).", evt.EventoId);
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var campaign = await db.Campaigns.FirstOrDefaultAsync(c => c.Id == evt.IdCampanha, ct);
        if (campaign is null)
        {
            _logger.LogWarning("Campanha {CampanhaId} não encontrada para o evento {EventoId}. Descartando.", evt.IdCampanha, evt.EventoId);
            return;
        }

        if (campaign.Status != CampaignStatus.Ativa)
        {
            _logger.LogWarning("Campanha {CampanhaId} não está mais ativa (Status={Status}). Evento {EventoId} ignorado.",
                campaign.Id, campaign.Status, evt.EventoId);
            return;
        }

        var donation = new Donation(
            evt.EventoId,
            evt.IdCampanha,
            evt.IdDoador,
            evt.NomeDoador,
            evt.ValorDoacao,
            evt.DataIntencaoUtc);

        campaign.RegistrarDoacaoProcessada(evt.ValorDoacao);
        db.Donations.Add(donation);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        // Invalida o cache do Painel de Transparência no Redis
        try
        {
            await cache.RemoveAsync(MessagingConstants.ActiveCampaignsCacheKey, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Doação salva no PostgreSQL, mas falha ao invalidar cache no Redis.");
        }

        DonationsProcessedCounter.Inc();
        DonationsAmountCounter.Inc((double)evt.ValorDoacao);

        _logger.LogInformation(
            "Doação processada com sucesso! EventoId={EventoId}, Campanha='{Titulo}', Valor=R$ {Valor:N2}, NovoTotal=R$ {Total:N2}",
            evt.EventoId,
            campaign.Titulo,
            evt.ValorDoacao,
            campaign.ValorTotalArrecadado);
    }

    private void CleanupRabbitMq()
    {
        try { _channel?.Close(); } catch { }
        try { _connection?.Close(); } catch { }
        _channel?.Dispose();
        _connection?.Dispose();
        _channel = null;
        _connection = null;
    }

    public override void Dispose()
    {
        CleanupRabbitMq();
        base.Dispose();
    }
}
