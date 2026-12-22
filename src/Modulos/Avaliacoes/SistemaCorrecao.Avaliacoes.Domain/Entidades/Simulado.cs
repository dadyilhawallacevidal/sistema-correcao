using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Avaliacoes.Domain;

/// <summary>Simulado (contrato do piloto, 1.3 e 2.1).</summary>
public sealed class Simulado : EntidadeDeTenant
{
    public const int NomeMinimo = 3;
    public const int NomeMaximo = 150;
    public const int AnoMinimo = 2000;
    public const int AnoMaximo = 2100;

    private readonly List<SimuladoTurma> _turmas = [];

    private Simulado()
    {
    }

    public Simulado(long tenantId, int codigo, string nome, int anoLetivo, DateOnly periodoInicio, DateOnly periodoFim)
        : base(tenantId)
    {
        Codigo = codigo;
        Atualizar(nome, anoLetivo, periodoInicio, periodoFim);
    }

    public int Codigo { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public int AnoLetivo { get; private set; }

    public DateOnly PeriodoInicio { get; private set; }

    public DateOnly PeriodoFim { get; private set; }

    public SituacaoSimulado Situacao { get; private set; } = SituacaoSimulado.Rascunho;

    public bool Ativo { get; private set; } = true;

    /// <summary>Sobe quando as turmas mudam: sem isso a linha do simulado não entraria na concorrência.</summary>
    public int Revisao { get; private set; }

    public IReadOnlyCollection<SimuladoTurma> Turmas => _turmas;

    public void Atualizar(string nome, int anoLetivo, DateOnly periodoInicio, DateOnly periodoFim)
    {
        if (periodoFim < periodoInicio)
        {
            throw new ArgumentException("O fim do período não pode ser anterior ao início.", nameof(periodoFim));
        }

        Nome = nome.Trim();
        AnoLetivo = anoLetivo;
        PeriodoInicio = periodoInicio;
        PeriodoFim = periodoFim;
    }

    public bool TemAsMesmasTurmas(IEnumerable<long> turmaIds)
        => _turmas.Select(t => t.TurmaId).ToHashSet().SetEquals(turmaIds);

    /// <summary>Troca o conjunto de turmas e devolve as que saíram.</summary>
    public IReadOnlyList<long> DefinirTurmas(IReadOnlyCollection<(long TurmaId, long UnidadeId)> turmas)
    {
        var novas = turmas.Select(t => t.TurmaId).ToHashSet();
        var removidas = _turmas.Where(t => !novas.Contains(t.TurmaId)).ToList();
        foreach (var turma in removidas)
        {
            _turmas.Remove(turma);
        }

        var atuais = _turmas.Select(t => t.TurmaId).ToHashSet();
        var incluidas = turmas.Where(t => !atuais.Contains(t.TurmaId)).DistinctBy(t => t.TurmaId).ToList();
        foreach (var (turmaId, unidadeId) in incluidas)
        {
            _turmas.Add(new SimuladoTurma(TenantId, turmaId, unidadeId));
        }

        if (removidas.Count > 0 || incluidas.Count > 0)
        {
            Revisao++;
        }

        return [.. removidas.Select(t => t.TurmaId)];
    }

    /// <summary>Com escopo de unidade, o simulado só existe para quem tem turma nele.</summary>
    public bool VisivelPara(long? unidadeId) => unidadeId is null || _turmas.Any(t => t.UnidadeId == unidadeId);

    public bool PodeTransicionarPara(SituacaoSimulado destino) => (Situacao, destino) is
        (SituacaoSimulado.Rascunho, SituacaoSimulado.EmAplicacao)
        or (SituacaoSimulado.EmAplicacao, SituacaoSimulado.Rascunho)
        or (SituacaoSimulado.EmAplicacao, SituacaoSimulado.Encerrado)
        or (SituacaoSimulado.Encerrado, SituacaoSimulado.EmAplicacao);

    public void Transicionar(SituacaoSimulado destino)
    {
        if (!PodeTransicionarPara(destino))
        {
            throw new InvalidOperationException($"Transição de {Situacao} para {destino} não existe.");
        }

        Situacao = destino;
    }

    public void Excluir() => Ativo = false;
}

/// <summary>Turma do simulado. A unidade é copiada da turma (imutável) para o escopo de unidade.</summary>
public sealed class SimuladoTurma : EntidadeDeTenant
{
    private SimuladoTurma()
    {
    }

    public SimuladoTurma(long tenantId, long turmaId, long unidadeId)
        : base(tenantId)
    {
        TurmaId = turmaId;
        UnidadeId = unidadeId;
    }

    public long SimuladoId { get; private set; }

    public long TurmaId { get; private set; }

    public long UnidadeId { get; private set; }
}

/// <summary>Fotografia do aluno no simulado: turma e unidade da geração dos cartões.</summary>
public sealed class SimuladoParticipante : EntidadeDeTenant
{
    private SimuladoParticipante()
    {
    }

    public SimuladoParticipante(long tenantId, long simuladoId, long alunoId, long turmaId, long unidadeId)
        : base(tenantId)
    {
        SimuladoId = simuladoId;
        AlunoId = alunoId;
        Mover(turmaId, unidadeId);
    }

    public long SimuladoId { get; private set; }

    public long AlunoId { get; private set; }

    public long TurmaId { get; private set; }

    public long UnidadeId { get; private set; }

    public void Mover(long turmaId, long unidadeId)
    {
        TurmaId = turmaId;
        UnidadeId = unidadeId;
    }
}
