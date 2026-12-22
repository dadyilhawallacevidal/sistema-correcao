using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Avaliacoes.Domain;

/// <summary>Uma linha do gabarito, como vem de quem salva a prova.</summary>
public sealed record DadosDaQuestao(int Numero, char? Gabarito, string Disciplina, string? Assunto, decimal? Peso, bool Anulada);

/// <summary>Prova do simulado (uma só): o gabarito e o template do cartão.</summary>
public sealed class Prova : EntidadeDeTenant
{
    private readonly List<ProvaQuestao> _questoes = [];

    private Prova()
    {
    }

    public Prova(long tenantId, long simuladoId)
        : base(tenantId)
    {
        SimuladoId = simuladoId;
    }

    public long SimuladoId { get; private set; }

    public long TemplateId { get; private set; }

    public int QtdQuestoes { get; private set; }

    public int QtdAlternativas { get; private set; }

    /// <summary>Fixada na primeira geração de cartões ou leitura (RN-34).</summary>
    public long? LayoutVersaoId { get; private set; }

    /// <summary>Uma alteração do gabarito ainda não virou pedido de recálculo.</summary>
    public bool RecalculoPendente { get; private set; }

    /// <summary>Sobe a cada alteração do gabarito, inclusive quando só as questões mudam.</summary>
    public int Revisao { get; private set; }

    public IReadOnlyCollection<ProvaQuestao> Questoes => _questoes;

    public bool GabaritoCompleto => _questoes.Count > 0 && _questoes.All(q => q.Gabarito is not null);

    public decimal? PesoTotal => _questoes.Any(q => q.Peso is not null) ? _questoes.Sum(q => q.Peso ?? 0) : null;

    public ProvaQuestao? Questao(int numero) => _questoes.FirstOrDefault(q => q.Numero == numero);

    /// <summary>Cria ou substitui o gabarito. Devolve verdadeiro quando o template mudou.</summary>
    public bool Definir(long templateId, int qtdAlternativas, IReadOnlyCollection<DadosDaQuestao> questoes)
    {
        var trocouTemplate = TemplateId != 0 && TemplateId != templateId;
        if (trocouTemplate)
        {
            LayoutVersaoId = null;
        }

        TemplateId = templateId;
        QtdAlternativas = qtdAlternativas;
        QtdQuestoes = questoes.Count;

        var novas = questoes.ToDictionary(q => q.Numero);
        _questoes.RemoveAll(q => !novas.ContainsKey(q.Numero));
        foreach (var dados in questoes.OrderBy(q => q.Numero))
        {
            if (Questao(dados.Numero) is { } atual)
            {
                atual.Definir(dados);
            }
            else
            {
                _questoes.Add(new ProvaQuestao(TenantId, dados));
            }
        }

        Revisao++;
        return trocouTemplate;
    }

    /// <summary>
    /// Altera uma linha do gabarito. Com <paramref name="recalcular"/>, deixa o marcador que só sai depois de o
    /// pedido de recálculo entrar na fila.
    /// </summary>
    public void AlterarQuestao(ProvaQuestao questao, DadosDaQuestao dados, bool recalcular)
    {
        questao.Definir(dados);
        RecalculoPendente |= recalcular;
        Revisao++;
    }

    public void FixarLayout(long layoutVersaoId) => LayoutVersaoId ??= layoutVersaoId;
}

public sealed class ProvaQuestao : EntidadeDeTenant
{
    private ProvaQuestao()
    {
    }

    public ProvaQuestao(long tenantId, DadosDaQuestao dados)
        : base(tenantId)
    {
        Numero = dados.Numero;
        Definir(dados);
    }

    public long ProvaId { get; private set; }

    public int Numero { get; private set; }

    public char? Gabarito { get; private set; }

    public string Disciplina { get; private set; } = string.Empty;

    public string? Assunto { get; private set; }

    public decimal? Peso { get; private set; }

    public bool Anulada { get; private set; }

    public DadosDaQuestao Dados => new(Numero, Gabarito, Disciplina, Assunto, Peso, Anulada);

    public void Definir(DadosDaQuestao dados)
    {
        Gabarito = dados.Gabarito;
        Disciplina = dados.Disciplina;
        Assunto = dados.Assunto;
        Peso = dados.Peso;
        Anulada = dados.Anulada;
    }
}
