using System.Text.Json;
using ConexaoSolidaria.CampaignsAPI.Data;
using ConexaoSolidaria.CampaignsAPI.DTOs;
using ConexaoSolidaria.Shared.Auth;
using ConexaoSolidaria.Shared.Domain;
using ConexaoSolidaria.Shared.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Prometheus;

namespace ConexaoSolidaria.CampaignsAPI.Controllers;

[ApiController]
[Route("api/campanhas")]
public class CampaignsController : ControllerBase
{
    private static readonly Counter CacheHitsCounter = Metrics.CreateCounter(
        "conexao_solidaria_transparency_cache_hits_total",
        "Total de acertos no cache Redis do Painel de Transparência.");

    private static readonly Counter CacheMissesCounter = Metrics.CreateCounter(
        "conexao_solidaria_transparency_cache_misses_total",
        "Total de falhas no cache Redis do Painel de Transparência.");

    private readonly CampaignsDbContext _dbContext;
    private readonly IDistributedCache _cache;
    private readonly ILogger<CampaignsController> _logger;

    public CampaignsController(
        CampaignsDbContext dbContext,
        IDistributedCache cache,
        ILogger<CampaignsController> logger)
    {
        _dbContext = dbContext;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// Painel de Transparência (Público): retorna apenas campanhas com status Ativa (com cache Redis).
    /// </summary>
    [HttpGet("/api/transparencia")]
    [HttpGet("ativas")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IEnumerable<TransparencyCampaignResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPublicTransparencyPanel(CancellationToken ct)
    {
        try
        {
            var cached = await _cache.GetStringAsync(MessagingConstants.ActiveCampaignsCacheKey, ct);
            if (!string.IsNullOrEmpty(cached))
            {
                CacheHitsCounter.Inc();
                Response.Headers["X-Cache"] = "HIT";
                var fromCache = JsonSerializer.Deserialize<List<TransparencyCampaignResponse>>(cached);
                return Ok(fromCache ?? new List<TransparencyCampaignResponse>());
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao ler cache Redis; consultando diretamente o PostgreSQL.");
        }

        CacheMissesCounter.Inc();
        Response.Headers["X-Cache"] = "MISS";

        var activeCampaigns = await _dbContext.Campaigns
            .AsNoTracking()
            .Where(c => c.Status == CampaignStatus.Ativa)
            .OrderByDescending(c => c.CriadoEm)
            .Select(c => new TransparencyCampaignResponse(
                c.Id,
                c.Titulo,
                c.Descricao,
                c.DataInicio,
                c.DataFim,
                c.MetaFinanceira,
                c.ValorTotalArrecadado,
                c.MetaFinanceira > 0 ? Math.Round((c.ValorTotalArrecadado / c.MetaFinanceira) * 100m, 2) : 0m
            ))
            .ToListAsync(ct);

        try
        {
            var payload = JsonSerializer.Serialize(activeCampaigns);
            await _cache.SetStringAsync(
                MessagingConstants.ActiveCampaignsCacheKey,
                payload,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2) },
                ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao gravar cache Redis.");
        }

        return Ok(activeCampaigns);
    }

    /// <summary>
    /// Lista todas as campanhas de qualquer status (acesso exclusivo GestorONG).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = Roles.GestorONG)]
    [ProducesResponseType(typeof(IEnumerable<CampaignResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllForManagement(CancellationToken ct)
    {
        var campaigns = await _dbContext.Campaigns
            .AsNoTracking()
            .OrderByDescending(c => c.CriadoEm)
            .Select(c => MapToResponse(c))
            .ToListAsync(ct);

        return Ok(campaigns);
    }

    /// <summary>
    /// Consulta detalhes de uma campanha específica.
    /// </summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CampaignResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var campaign = await _dbContext.Campaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (campaign is null)
            return NotFound(new { erro = "Campanha não encontrada." });

        return Ok(MapToResponse(campaign));
    }

    /// <summary>
    /// Cria uma nova campanha de arrecadação (acesso exclusivo GestorONG).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.GestorONG)]
    [ProducesResponseType(typeof(CampaignResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateCampaignRequest request, CancellationToken ct)
    {
        try
        {
            var campaign = Campaign.Create(
                request.Titulo,
                request.Descricao,
                request.DataInicio,
                request.DataFim,
                request.MetaFinanceira,
                request.Status);

            _dbContext.Campaigns.Add(campaign);
            await _dbContext.SaveChangesAsync(ct);
            await InvalidateCacheSafeAsync(ct);

            _logger.LogInformation("Campanha criada: {CampaignId} - {Titulo}", campaign.Id, campaign.Titulo);

            return CreatedAtAction(nameof(GetById), new { id = campaign.Id }, MapToResponse(campaign));
        }
        catch (DomainException ex)
        {
            return BadRequest(new { erro = ex.Message });
        }
    }

    /// <summary>
    /// Atualiza dados ou status de uma campanha existente (acesso exclusivo GestorONG).
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.GestorONG)]
    [ProducesResponseType(typeof(CampaignResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateCampaignRequest request, CancellationToken ct)
    {
        var campaign = await _dbContext.Campaigns.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (campaign is null)
            return NotFound(new { erro = "Campanha não encontrada." });

        try
        {
            campaign.Update(
                request.Titulo,
                request.Descricao,
                request.DataInicio,
                request.DataFim,
                request.MetaFinanceira,
                request.Status);

            await _dbContext.SaveChangesAsync(ct);
            await InvalidateCacheSafeAsync(ct);

            _logger.LogInformation("Campanha atualizada: {CampaignId} (Status: {Status})", campaign.Id, campaign.Status);

            return Ok(MapToResponse(campaign));
        }
        catch (DomainException ex)
        {
            return BadRequest(new { erro = ex.Message });
        }
    }

    private async Task InvalidateCacheSafeAsync(CancellationToken ct)
    {
        try
        {
            await _cache.RemoveAsync(MessagingConstants.ActiveCampaignsCacheKey, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao invalidar cache Redis.");
        }
    }

    private static CampaignResponse MapToResponse(Campaign c) =>
        new(
            c.Id,
            c.Titulo,
            c.Descricao,
            c.DataInicio,
            c.DataFim,
            c.MetaFinanceira,
            c.ValorTotalArrecadado,
            c.MetaFinanceira > 0 ? Math.Round((c.ValorTotalArrecadado / c.MetaFinanceira) * 100m, 2) : 0m,
            c.Status
        );
}
