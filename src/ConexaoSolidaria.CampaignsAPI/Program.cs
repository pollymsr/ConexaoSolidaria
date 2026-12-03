using ConexaoSolidaria.CampaignsAPI.Data;
using ConexaoSolidaria.CampaignsAPI.Services;
using ConexaoSolidaria.Shared.Auth;
using ConexaoSolidaria.Shared.Domain;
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
        Title = "Conexão Solidária - Campaigns & Donations API",
        Version = "v1",
        Description = "Gestão de campanhas (GestorONG), Painel de Transparência público (Redis Cache) e recebimento assíncrono de doações (RabbitMQ)."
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

builder.Services.AddDbContext<CampaignsDbContext>(options =>
    options.UseNpgsql(connectionString));

var redisConnection = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnection;
    options.InstanceName = "ConexaoSolidaria:";
});

builder.Services.AddSingleton<IDonationEventPublisher, RabbitMqDonationPublisher>();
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
            var db = scope.ServiceProvider.GetRequiredService<CampaignsDbContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

            await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS campaigns;");
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS campaigns.campanhas (
                    "Id" uuid NOT NULL PRIMARY KEY,
                    "Titulo" character varying(200) NOT NULL,
                    "Descricao" character varying(2000) NOT NULL,
                    "DataInicio" timestamp with time zone NOT NULL,
                    "DataFim" timestamp with time zone NOT NULL,
                    "MetaFinanceira" numeric(18,2) NOT NULL,
                    "ValorTotalArrecadado" numeric(18,2) NOT NULL DEFAULT 0,
                    "Status" character varying(30) NOT NULL,
                    "CriadoEm" timestamp with time zone NOT NULL,
                    "AtualizadoEm" timestamp with time zone NOT NULL
                );
            """);
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS campaigns.doacoes (
                    "Id" uuid NOT NULL PRIMARY KEY,
                    "EventoId" uuid NOT NULL UNIQUE,
                    "CampanhaId" uuid NOT NULL,
                    "DoadorId" uuid NOT NULL,
                    "NomeDoador" character varying(150) NOT NULL,
                    "ValorDoacao" numeric(18,2) NOT NULL,
                    "DataIntencaoUtc" timestamp with time zone NOT NULL,
                    "ProcessadaEmUtc" timestamp with time zone NOT NULL
                );
            """);

            if (!await db.Campaigns.AnyAsync())
            {
                var sample = Campaign.Create(
                    titulo: "Volta às Aulas Esperança Solidária",
                    descricao: "Arrecadação para compra de kits completos de material escolar e uniformes para 150 crianças acolhidas.",
                    dataInicio: DateTime.UtcNow.AddDays(-2),
                    dataFim: DateTime.UtcNow.AddMonths(3),
                    metaFinanceira: 15000m,
                    status: CampaignStatus.Ativa);

                db.Campaigns.Add(sample);
                await db.SaveChangesAsync();
                logger.LogInformation("Campanha inicial de exemplo cadastrada: {Titulo}", sample.Titulo);
            }

            return;
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning(ex, "Tentativa {Attempt}/{Max} de inicialização do banco CampaignsAPI falhou. Aguardando...", attempt, maxAttempts);
            if (attempt == maxAttempts) throw;
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}
