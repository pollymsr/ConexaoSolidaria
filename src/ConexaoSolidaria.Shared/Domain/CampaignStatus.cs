using System.Text.Json.Serialization;

namespace ConexaoSolidaria.Shared.Domain;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CampaignStatus
{
    Ativa = 1,
    Concluida = 2,
    Cancelada = 3
}
