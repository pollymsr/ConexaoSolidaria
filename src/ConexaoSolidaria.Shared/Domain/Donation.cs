namespace ConexaoSolidaria.Shared.Domain;

public class Donation
{
    public Guid Id { get; private set; }
    public Guid EventoId { get; private set; }
    public Guid CampanhaId { get; private set; }
    public Guid DoadorId { get; private set; }
    public string NomeDoador { get; private set; } = string.Empty;
    public decimal ValorDoacao { get; private set; }
    public DateTime DataIntencaoUtc { get; private set; }
    public DateTime ProcessadaEmUtc { get; private set; }

    protected Donation() { }

    public Donation(
        Guid eventoId,
        Guid campanhaId,
        Guid doadorId,
        string nomeDoador,
        decimal valorDoacao,
        DateTime dataIntencaoUtc)
    {
        if (valorDoacao <= 0)
            throw new DomainException("O valor da doação deve ser maior que zero.");

        Id = Guid.NewGuid();
        EventoId = eventoId;
        CampanhaId = campanhaId;
        DoadorId = doadorId;
        NomeDoador = string.IsNullOrWhiteSpace(nomeDoador) ? "Doador" : nomeDoador.Trim();
        ValorDoacao = valorDoacao;
        DataIntencaoUtc = DateTime.SpecifyKind(dataIntencaoUtc, DateTimeKind.Utc);
        ProcessadaEmUtc = DateTime.UtcNow;
    }
}
