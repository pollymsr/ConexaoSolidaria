using ConexaoSolidaria.Shared.Domain;

namespace ConexaoSolidaria.Tests;

public class CampaignDomainTests
{
    [Fact]
    public void Create_WithValidData_ShouldCreateActiveCampaignWithZeroRaised()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var campaign = Campaign.Create(
            "Campanha de Natal",
            "Presentes e cestas básicas para crianças acolhidas.",
            now,
            now.AddDays(30),
            10000m,
            CampaignStatus.Ativa,
            now);

        Assert.NotEqual(Guid.Empty, campaign.Id);
        Assert.Equal("Campanha de Natal", campaign.Titulo);
        Assert.Equal(10000m, campaign.MetaFinanceira);
        Assert.Equal(0m, campaign.ValorTotalArrecadado);
        Assert.Equal(CampaignStatus.Ativa, campaign.Status);
    }

    [Fact]
    public void Create_WithEndDateInThePast_ShouldThrowDomainException()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

        var ex = Assert.Throws<DomainException>(() =>
            Campaign.Create(
                "Campanha Expirada",
                "Descrição válida",
                now.AddDays(-10),
                now.AddDays(-1),
                5000m,
                CampaignStatus.Ativa,
                now));

        Assert.Contains("passado", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Create_WithNonPositiveGoal_ShouldThrowDomainException(decimal invalidGoal)
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

        var ex = Assert.Throws<DomainException>(() =>
            Campaign.Create(
                "Campanha Inválida",
                "Descrição válida",
                now,
                now.AddDays(15),
                invalidGoal,
                CampaignStatus.Ativa,
                now));

        Assert.Contains("maior que zero", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(CampaignStatus.Concluida)]
    [InlineData(CampaignStatus.Cancelada)]
    public void ValidateCanReceiveDonation_WhenCampaignIsNotActive_ShouldThrowDomainException(CampaignStatus blockedStatus)
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var campaign = Campaign.Create(
            "Campanha Encerrada",
            "Descrição válida",
            now,
            now.AddDays(10),
            5000m,
            blockedStatus,
            now);

        var ex = Assert.Throws<DomainException>(() =>
            campaign.ValidateCanReceiveDonation(150m, now));

        Assert.Contains(blockedStatus.ToString(), ex.Message);
    }

    [Fact]
    public void RegistrarDoacaoProcessada_ShouldAccumulateTotalRaised()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var campaign = Campaign.Create(
            "Biblioteca Comunitária",
            "Aquisição de livros infantis.",
            now,
            now.AddDays(30),
            3000m,
            CampaignStatus.Ativa,
            now);

        campaign.RegistrarDoacaoProcessada(250.50m);
        campaign.RegistrarDoacaoProcessada(149.50m);

        Assert.Equal(400.00m, campaign.ValorTotalArrecadado);
    }
}
