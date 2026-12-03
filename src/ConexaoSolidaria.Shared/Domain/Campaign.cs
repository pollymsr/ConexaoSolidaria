namespace ConexaoSolidaria.Shared.Domain;

public class Campaign
{
    public Guid Id { get; private set; }
    public string Titulo { get; private set; } = string.Empty;
    public string Descricao { get; private set; } = string.Empty;
    public DateTime DataInicio { get; private set; }
    public DateTime DataFim { get; private set; }
    public decimal MetaFinanceira { get; private set; }
    public decimal ValorTotalArrecadado { get; private set; }
    public CampaignStatus Status { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public DateTime AtualizadoEm { get; private set; }

    protected Campaign() { }

    public static Campaign Create(
        string titulo,
        string descricao,
        DateTime dataInicio,
        DateTime dataFim,
        decimal metaFinanceira,
        CampaignStatus status = CampaignStatus.Ativa,
        DateTime? nowUtc = null)
    {
        var referenceNow = (nowUtc ?? DateTime.UtcNow).ToUniversalTime();
        var inicioUtc = DateTime.SpecifyKind(dataInicio, DateTimeKind.Utc);
        var fimUtc = DateTime.SpecifyKind(dataFim, DateTimeKind.Utc);

        ValidateCommonFields(titulo, descricao, inicioUtc, fimUtc, metaFinanceira);

        if (fimUtc <= referenceNow)
            throw new DomainException("Uma campanha não pode ser criada com a data de término no passado.");

        return new Campaign
        {
            Id = Guid.NewGuid(),
            Titulo = titulo.Trim(),
            Descricao = descricao.Trim(),
            DataInicio = inicioUtc,
            DataFim = fimUtc,
            MetaFinanceira = metaFinanceira,
            ValorTotalArrecadado = 0m,
            Status = status,
            CriadoEm = referenceNow,
            AtualizadoEm = referenceNow
        };
    }

    public void Update(
        string titulo,
        string descricao,
        DateTime dataInicio,
        DateTime dataFim,
        decimal metaFinanceira,
        CampaignStatus status,
        DateTime? nowUtc = null)
    {
        var referenceNow = (nowUtc ?? DateTime.UtcNow).ToUniversalTime();
        var inicioUtc = DateTime.SpecifyKind(dataInicio, DateTimeKind.Utc);
        var fimUtc = DateTime.SpecifyKind(dataFim, DateTimeKind.Utc);

        ValidateCommonFields(titulo, descricao, inicioUtc, fimUtc, metaFinanceira);

        if (status == CampaignStatus.Ativa && fimUtc <= referenceNow)
            throw new DomainException("Uma campanha ativa não pode ter a data de término no passado.");

        Titulo = titulo.Trim();
        Descricao = descricao.Trim();
        DataInicio = inicioUtc;
        DataFim = fimUtc;
        MetaFinanceira = metaFinanceira;
        Status = status;
        AtualizadoEm = referenceNow;
    }

    public void ValidateCanReceiveDonation(decimal valorDoacao, DateTime? nowUtc = null)
    {
        if (Status != CampaignStatus.Ativa)
            throw new DomainException($"Doações não são permitidas para campanhas com status '{Status}'.");

        var referenceNow = (nowUtc ?? DateTime.UtcNow).ToUniversalTime();
        if (DataFim <= referenceNow)
            throw new DomainException("Esta campanha já ultrapassou a data de encerramento.");

        if (valorDoacao <= 0)
            throw new DomainException("O valor da doação deve ser maior que zero.");
    }

    public void RegistrarDoacaoProcessada(decimal valorDoacao)
    {
        if (valorDoacao <= 0)
            throw new DomainException("O valor da doação processada deve ser maior que zero.");

        ValorTotalArrecadado += valorDoacao;
        AtualizadoEm = DateTime.UtcNow;
    }

    private static void ValidateCommonFields(
        string titulo,
        string descricao,
        DateTime dataInicioUtc,
        DateTime dataFimUtc,
        decimal metaFinanceira)
    {
        if (string.IsNullOrWhiteSpace(titulo))
            throw new DomainException("O título da campanha é obrigatório.");

        if (string.IsNullOrWhiteSpace(descricao))
            throw new DomainException("A descrição da campanha é obrigatória.");

        if (metaFinanceira <= 0)
            throw new DomainException("A meta financeira deve ser maior que zero.");

        if (dataFimUtc <= dataInicioUtc)
            throw new DomainException("A data de término deve ser posterior à data de início.");
    }
}
