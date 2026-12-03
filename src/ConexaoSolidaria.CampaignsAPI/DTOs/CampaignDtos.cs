using System.ComponentModel.DataAnnotations;
using ConexaoSolidaria.Shared.Domain;

namespace ConexaoSolidaria.CampaignsAPI.DTOs;

public record CreateCampaignRequest(
    [Required(ErrorMessage = "O título é obrigatório.")]
    string Titulo,

    [Required(ErrorMessage = "A descrição é obrigatória.")]
    string Descricao,

    [Required]
    DateTime DataInicio,

    [Required]
    DateTime DataFim,

    [Range(0.01, double.MaxValue, ErrorMessage = "A meta financeira deve ser maior que zero.")]
    decimal MetaFinanceira,

    CampaignStatus Status = CampaignStatus.Ativa
);

public record UpdateCampaignRequest(
    [Required(ErrorMessage = "O título é obrigatório.")]
    string Titulo,

    [Required(ErrorMessage = "A descrição é obrigatória.")]
    string Descricao,

    [Required]
    DateTime DataInicio,

    [Required]
    DateTime DataFim,

    [Range(0.01, double.MaxValue, ErrorMessage = "A meta financeira deve ser maior que zero.")]
    decimal MetaFinanceira,

    [Required]
    CampaignStatus Status
);

public record CampaignResponse(
    Guid Id,
    string Titulo,
    string Descricao,
    DateTime DataInicio,
    DateTime DataFim,
    decimal MetaFinanceira,
    decimal ValorTotalArrecadado,
    decimal PercentualAtingido,
    CampaignStatus Status
);

public record TransparencyCampaignResponse(
    Guid Id,
    string Titulo,
    string Descricao,
    DateTime DataInicio,
    DateTime DataFim,
    decimal MetaFinanceira,
    decimal ValorTotalArrecadado,
    decimal PercentualAtingido
);

public record CreateDonationIntentRequest(
    [Required(ErrorMessage = "O IdCampanha é obrigatório.")]
    Guid IdCampanha,

    [Range(0.01, double.MaxValue, ErrorMessage = "O valor da doação deve ser maior que zero.")]
    decimal ValorDoacao
);

public record DonationIntentAcceptedResponse(
    Guid EventoId,
    Guid IdCampanha,
    decimal ValorDoacao,
    string Status,
    string Mensagem,
    DateTime DataIntencaoUtc
);
