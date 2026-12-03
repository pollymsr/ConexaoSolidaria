using ConexaoSolidaria.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace ConexaoSolidaria.CampaignsAPI.Data;

public class CampaignsDbContext : DbContext
{
    public CampaignsDbContext(DbContextOptions<CampaignsDbContext> options) : base(options) { }

    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<Donation> Donations => Set<Donation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("campaigns");

        modelBuilder.Entity<Campaign>(entity =>
        {
            entity.ToTable("campanhas");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.Titulo).IsRequired().HasMaxLength(200);
            entity.Property(c => c.Descricao).IsRequired().HasMaxLength(2000);
            entity.Property(c => c.MetaFinanceira).HasPrecision(18, 2);
            entity.Property(c => c.ValorTotalArrecadado).HasPrecision(18, 2);
            entity.Property(c => c.Status).HasConversion<string>().HasMaxLength(30);
        });

        modelBuilder.Entity<Donation>(entity =>
        {
            entity.ToTable("doacoes");
            entity.HasKey(d => d.Id);

            entity.HasIndex(d => d.EventoId).IsUnique();
            entity.HasIndex(d => d.CampanhaId);
            entity.Property(d => d.NomeDoador).IsRequired().HasMaxLength(150);
            entity.Property(d => d.ValorDoacao).HasPrecision(18, 2);
        });
    }
}
