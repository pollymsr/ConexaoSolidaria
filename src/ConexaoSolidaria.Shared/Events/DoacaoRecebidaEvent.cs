namespace ConexaoSolidaria.Shared.Events;

public record DoacaoRecebidaEvent(
    Guid EventoId,
    Guid IdCampanha,
    Guid IdDoador,
    string NomeDoador,
    decimal ValorDoacao,
    DateTime DataIntencaoUtc
);

public static class MessagingConstants
{
    public const string ExchangeName = "conexao.solidaria.events";
    public const string DonationsQueueName = "doacoes.recebidas";
    public const string DonationsRoutingKey = "doacao.recebida";
    public const string ActiveCampaignsCacheKey = "transparency:active_campaigns";
}
