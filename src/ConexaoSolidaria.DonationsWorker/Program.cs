using ConexaoSolidaria.DonationsWorker.Data;
using ConexaoSolidaria.DonationsWorker.Services;
using Microsoft.EntityFrameworkCore;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("PostgreSQL")
    ?? throw new InvalidOperationException("ConnectionStrings:PostgreSQL não configurada.");

builder.Services.AddDbContext<WorkerDbContext>(options =>
    options.UseNpgsql(connectionString));

var redisConnection = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnection;
    options.InstanceName = "ConexaoSolidaria:";
});

builder.Services.AddHostedService<DonationConsumerService>();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    servico = "ConexaoSolidaria.DonationsWorker",
    status = "Ativo e consumindo fila RabbitMQ"
}));

app.MapHealthChecks("/health");
app.MapMetrics("/metrics");

app.Run();
