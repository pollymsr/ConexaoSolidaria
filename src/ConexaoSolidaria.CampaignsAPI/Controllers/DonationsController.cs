using System.Security.Claims;
using ConexaoSolidaria.CampaignsAPI.Data;
using ConexaoSolidaria.CampaignsAPI.DTOs;
using ConexaoSolidaria.CampaignsAPI.Services;
using ConexaoSolidaria.Shared.Auth;
using ConexaoSolidaria.Shared.Domain;
using ConexaoSolidaria.Shared.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Prometheus;

namespace ConexaoSolidaria.CampaignsAPI.Controllers;

[ApiController]
[Route("api/doacoes")]
public class DonationsController : ControllerBase
{
    private static readonly Counter DonationIntentsPublishedCounter = Metrics.CreateCounter(
        "conexao_solidaria_donation_intents_published_total",
        "Total de intenções de doação publicadas na fila RabbitMQ.");

    private readonly CampaignsDbContext _dbContext;
    private readonly IDonationEventPublisher _eventPublisher;
    private readonly ILogger<DonationsController> _logger;

    public DonationsController(
        CampaignsDbContext dbContext,
        IDonationEventPublisher eventPublisher,
        ILogger<DonationsController> logger)
    {
        _dbContext = dbContext;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    /// <summary>
    /// Recebe uma intenção de doação de um Doador logado e publica DoacaoRecebidaEvent no RabbitMQ.
    /// NÃO atualiza o saldo da campanha diretamente no banco (responsabilidade do DonationsWorker).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.Doador)]
    [ProducesResponseType(typeof(DonationIntentAcceptedResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateDonationIntent([FromBody] CreateDonationIntentRequest request, CancellationToken ct)
    {
        var campaign = await _dbContext.Campaigns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.IdCampanha, ct);

        if (campaign is null)
            return NotFound(new { erro = "Campanha não encontrada." });

        try
        {
            campaign.ValidateCanReceiveDonation(request.ValorDoacao);
        }
        catch (DomainException ex)
        {
            return BadRequest(new { erro = ex.Message });
        }

        var donorIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(donorIdStr, out var donorId))
            return Unauthorized(new { erro = "Identificador do doador inválido no token." });

        var donorName = User.FindFirstValue(ClaimTypes.Name) ?? "Doador";

        var donationEvent = new DoacaoRecebidaEvent(
            EventoId: Guid.NewGuid(),
            IdCampanha: campaign.Id,
            IdDoador: donorId,
            NomeDoador: donorName,
            ValorDoacao: request.ValorDoacao,
            DataIntencaoUtc: DateTime.UtcNow
        );

        _eventPublisher.PublishDonationReceived(donationEvent);
        DonationIntentsPublishedCounter.Inc();

        _logger.LogInformation(
            "Intenção de doação aceita e enfileirada. EventoId={EventoId}, Campanha={CampanhaId}, Valor={Valor}",
            donationEvent.EventoId,
            donationEvent.IdCampanha,
            donationEvent.ValorDoacao);

        return Accepted(new DonationIntentAcceptedResponse(
            donationEvent.EventoId,
            donationEvent.IdCampanha,
            donationEvent.ValorDoacao,
            "Enfileirada",
            "Intenção de doação recebida! O processamento assíncrono atualizará o Painel de Transparência em instantes.",
            donationEvent.DataIntencaoUtc
        ));
    }

    /// <summary>
    /// Retorna o histórico de doações já processadas do doador autenticado.
    /// </summary>
    [HttpGet("minhas")]
    [Authorize(Roles = Roles.Doador)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyDonations(CancellationToken ct)
    {
        var donorIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(donorIdStr, out var donorId))
            return Unauthorized();

        var donations = await _dbContext.Donations
            .AsNoTracking()
            .Where(d => d.DoadorId == donorId)
            .OrderByDescending(d => d.ProcessadaEmUtc)
            .ToListAsync(ct);

        return Ok(donations);
    }
}
