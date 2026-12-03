using ConexaoSolidaria.Shared.Auth;
using ConexaoSolidaria.UsersAPI.Data;
using ConexaoSolidaria.UsersAPI.Domain;
using ConexaoSolidaria.UsersAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Conexão Solidária - Users & Auth API",
        Version = "v1",
        Description = "Microsserviço de autenticação JWT, RBAC (GestorONG e Doador) e cadastro de doadores da ONG Esperança Solidária."
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Informe o token JWT no formato: Bearer {seu_token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var connectionString = builder.Configuration.GetConnectionString("PostgreSQL")
    ?? throw new InvalidOperationException("ConnectionStrings:PostgreSQL não configurada.");

builder.Services.AddDbContext<UsersDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddConexaoSolidariaJwtAuth(builder.Configuration);
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

var app = builder.Build();

await InitializeDatabaseAsync(app);

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("AllowAll");
app.UseHttpMetrics();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");
app.MapMetrics("/metrics");

app.Run();

static async Task InitializeDatabaseAsync(WebApplication app)
{
    const int maxAttempts = 10;
    for (int attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

            await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS users;");
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS users.usuarios (
                    "Id" uuid NOT NULL PRIMARY KEY,
                    "NomeCompleto" character varying(150) NOT NULL,
                    "Email" character varying(180) NOT NULL UNIQUE,
                    "Cpf" character varying(11) NOT NULL UNIQUE,
                    "SenhaHash" character varying(255) NOT NULL,
                    "Role" character varying(30) NOT NULL,
                    "CriadoEmUtc" timestamp with time zone NOT NULL
                );
            """);

            var gestorEmail = (config["Seed:GestorEmail"] ?? "gestor@esperancasolidaria.org.br").Trim().ToLowerInvariant();
            var gestorPassword = config["Seed:GestorPassword"] ?? "Gestor@123";

            if (!await db.Users.AnyAsync(u => u.Email == gestorEmail))
            {
                db.Users.Add(new User
                {
                    NomeCompleto = "Gestor ONG Esperança Solidária",
                    Email = gestorEmail,
                    Cpf = "52998224725",
                    SenhaHash = BCrypt.Net.BCrypt.HashPassword(gestorPassword),
                    Role = Roles.GestorONG,
                    CriadoEmUtc = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
                logger.LogInformation("Usuário GestorONG padrão inicializado: {Email}", gestorEmail);
            }

            return;
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning(ex, "Tentativa {Attempt}/{Max} de inicialização do banco UsersAPI falhou. Aguardando...", attempt, maxAttempts);
            if (attempt == maxAttempts) throw;
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}
