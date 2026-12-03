using System.Security.Claims;
using ConexaoSolidaria.Shared.Auth;
using ConexaoSolidaria.Shared.Validation;
using ConexaoSolidaria.UsersAPI.Data;
using ConexaoSolidaria.UsersAPI.Domain;
using ConexaoSolidaria.UsersAPI.DTOs;
using ConexaoSolidaria.UsersAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Prometheus;

namespace ConexaoSolidaria.UsersAPI.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private static readonly Counter RegisteredDonorsCounter = Metrics.CreateCounter(
        "conexao_solidaria_donors_registered_total",
        "Total de doadores cadastrados na plataforma.");

    private static readonly Counter LoginsCounter = Metrics.CreateCounter(
        "conexao_solidaria_logins_total",
        "Total de logins realizados com sucesso.",
        new CounterConfiguration { LabelNames = new[] { "role" } });

    private readonly UsersDbContext _dbContext;
    private readonly ITokenService _tokenService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UsersDbContext dbContext,
        ITokenService tokenService,
        ILogger<AuthController> logger)
    {
        _dbContext = dbContext;
        _tokenService = tokenService;
        _logger = logger;
    }

    /// <summary>
    /// Cadastro público de novo doador com validação de CPF, e-mail único e senha com hash BCrypt.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterDonor([FromBody] RegisterDonorRequest request, CancellationToken ct)
    {
        if (!CpfValidator.IsValid(request.Cpf))
            return BadRequest(new { erro = "CPF inválido. Informe um CPF válido com 11 dígitos." });

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var sanitizedCpf = CpfValidator.Sanitize(request.Cpf);

        var emailExists = await _dbContext.Users.AnyAsync(u => u.Email == normalizedEmail, ct);
        if (emailExists)
            return Conflict(new { erro = "Já existe um usuário cadastrado com este e-mail." });

        var cpfExists = await _dbContext.Users.AnyAsync(u => u.Cpf == sanitizedCpf, ct);
        if (cpfExists)
            return Conflict(new { erro = "Já existe um usuário cadastrado com este CPF." });

        var user = new User
        {
            NomeCompleto = request.NomeCompleto.Trim(),
            Email = normalizedEmail,
            Cpf = sanitizedCpf,
            SenhaHash = BCrypt.Net.BCrypt.HashPassword(request.Senha),
            Role = Roles.Doador,
            CriadoEmUtc = DateTime.UtcNow
        };

        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync(ct);

        RegisteredDonorsCounter.Inc();
        _logger.LogInformation("Novo doador cadastrado: {UserId} ({Email})", user.Id, user.Email);

        var (token, expiresAtUtc) = _tokenService.GenerateToken(user);
        var response = new AuthResponse(
            token,
            expiresAtUtc,
            new UserResponse(user.Id, user.NomeCompleto, user.Email, CpfValidator.Format(user.Cpf), user.Role, user.CriadoEmUtc)
        );

        return CreatedAtAction(nameof(Me), response);
    }

    /// <summary>
    /// Autenticação de GestorONG ou Doador retornando Token JWT.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Senha, user.SenhaHash))
            return Unauthorized(new { erro = "E-mail ou senha inválidos." });

        var (token, expiresAtUtc) = _tokenService.GenerateToken(user);
        LoginsCounter.WithLabels(user.Role).Inc();

        _logger.LogInformation("Login realizado com sucesso: {UserId} ({Role})", user.Id, user.Role);

        return Ok(new AuthResponse(
            token,
            expiresAtUtc,
            new UserResponse(user.Id, user.NomeCompleto, user.Email, CpfValidator.Format(user.Cpf), user.Role, user.CriadoEmUtc)
        ));
    }

    /// <summary>
    /// Retorna os dados do usuário autenticado a partir do JWT.
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var userId))
            return Unauthorized();

        var user = await _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return NotFound();

        return Ok(new UserResponse(user.Id, user.NomeCompleto, user.Email, CpfValidator.Format(user.Cpf), user.Role, user.CriadoEmUtc));
    }

    /// <summary>
    /// Lista todos os usuários cadastrados (acesso exclusivo para GestorONG).
    /// </summary>
    [HttpGet("users")]
    [Authorize(Roles = Roles.GestorONG)]
    [ProducesResponseType(typeof(IEnumerable<UserResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListUsers(CancellationToken ct)
    {
        var users = await _dbContext.Users
            .AsNoTracking()
            .OrderByDescending(u => u.CriadoEmUtc)
            .Select(u => new UserResponse(u.Id, u.NomeCompleto, u.Email, CpfValidator.Format(u.Cpf), u.Role, u.CriadoEmUtc))
            .ToListAsync(ct);

        return Ok(users);
    }
}
