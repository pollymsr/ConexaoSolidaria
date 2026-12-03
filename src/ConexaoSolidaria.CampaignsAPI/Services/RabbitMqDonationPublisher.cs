using System.Text;
using System.Text.Json;
using ConexaoSolidaria.Shared.Events;
using RabbitMQ.Client;

namespace ConexaoSolidaria.CampaignsAPI.Services;

public interface IDonationEventPublisher
{
    void PublishDonationReceived(DoacaoRecebidaEvent donationEvent);
}

public class RabbitMqDonationPublisher : IDonationEventPublisher, IDisposable
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<RabbitMqDonationPublisher> _logger;
    private readonly object _lock = new();
    private IConnection? _connection;
    private IModel? _channel;

    public RabbitMqDonationPublisher(
        IConfiguration configuration,
        ILogger<RabbitMqDonationPublisher> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    private IModel EnsureChannel()
    {
        if (_channel is { IsOpen: true } && _connection is { IsOpen: true })
            return _channel;

        lock (_lock)
        {
            if (_channel is { IsOpen: true } && _connection is { IsOpen: true })
                return _channel;

            var factory = new ConnectionFactory
            {
                HostName = _configuration["RabbitMQ:Host"] ?? "localhost",
                Port = int.TryParse(_configuration["RabbitMQ:Port"], out var port) ? port : 5672,
                UserName = _configuration["RabbitMQ:Username"] ?? "guest",
                Password = _configuration["RabbitMQ:Password"] ?? "guest",
                AutomaticRecoveryEnabled = true
            };

            _connection = factory.CreateConnection("ConexaoSolidaria.CampaignsAPI.Publisher");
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

            return _channel;
        }
    }

    public void PublishDonationReceived(DoacaoRecebidaEvent donationEvent)
    {
        var channel = EnsureChannel();

        var json = JsonSerializer.Serialize(donationEvent);
        var body = Encoding.UTF8.GetBytes(json);

        var properties = channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.ContentType = "application/json";
        properties.MessageId = donationEvent.EventoId.ToString();

        lock (_lock)
        {
            channel.BasicPublish(
                exchange: MessagingConstants.ExchangeName,
                routingKey: MessagingConstants.DonationsRoutingKey,
                basicProperties: properties,
                body: body);
        }

        _logger.LogInformation(
            "Evento DoacaoRecebidaEvent publicado no RabbitMQ. EventoId={EventoId}, CampanhaId={CampanhaId}, Valor={Valor}",
            donationEvent.EventoId,
            donationEvent.IdCampanha,
            donationEvent.ValorDoacao);
    }

    public void Dispose()
    {
        try { _channel?.Close(); } catch { }
        try { _connection?.Close(); } catch { }
        _channel?.Dispose();
        _connection?.Dispose();
    }
}
