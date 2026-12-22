using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Cadastros.Domain;

/// <summary>Uma planilha de alunos e a sua máquina de estados (contrato do piloto, 2.6).</summary>
public sealed class ImportacaoAlunos : EntidadeDeTenant
{
    public const int NomeArquivoMaximo = 255;

    public ImportacaoAlunos(long tenantId, string nomeArquivo, int anoLetivo, long? unidadeId, int totalLinhas)
        : base(tenantId)
    {
        NomeArquivo = nomeArquivo.Length <= NomeArquivoMaximo ? nomeArquivo : nomeArquivo[..NomeArquivoMaximo];
        AnoLetivo = anoLetivo;
        UnidadeId = unidadeId;
        TotalLinhas = totalLinhas;
    }

    private ImportacaoAlunos()
    {
    }

    public string NomeArquivo { get; private set; } = string.Empty;

    public int AnoLetivo { get; private set; }

    /// <summary>Unidade à qual quem enviou estava restrito: é o escopo da conferência e da gravação.</summary>
    public long? UnidadeId { get; private set; }

    public EstadoImportacao Estado { get; private set; } = EstadoImportacao.Enviada;

    public bool AtualizarExistentes { get; private set; }

    public int TotalLinhas { get; private set; }

    public int Prontas { get; private set; }

    public int Avisos { get; private set; }

    public int Erros { get; private set; }

    public int Importadas { get; private set; }

    /// <summary>Último job disparado para a importação.</summary>
    public Guid? JobId { get; private set; }

    public DateTime? FinalizadaEm { get; private set; }

    /// <summary>Planilha e linhas já foram apagadas (minimização de dados).</summary>
    public bool ConteudoApagado { get; private set; }

    /// <summary>Concorrência otimista: sobe a cada transição.</summary>
    public int Versao { get; private set; }

    public void Mapear(bool atualizarExistentes)
    {
        Transitar(EstadoImportacao.Validando, "A importação não pode mais ser mapeada.",
            EstadoImportacao.Enviada, EstadoImportacao.Validada);
        AtualizarExistentes = atualizarExistentes;
        Prontas = Avisos = Erros = 0;
    }

    /// <summary>
    /// A conferência não entrou na fila: volta a <c>Enviada</c>, porque o mapeamento novo já apagou as linhas da
    /// conferência anterior.
    /// </summary>
    public void DesfazerMapeamento()
        => Transitar(EstadoImportacao.Enviada, "A importação não está em validação.", EstadoImportacao.Validando);

    public void ConcluirValidacao(int prontas, int avisos, int erros)
    {
        Transitar(EstadoImportacao.Validada, "A importação não está em validação.", EstadoImportacao.Validando);
        (Prontas, Avisos, Erros) = (prontas, avisos, erros);
    }

    public void Confirmar()
        => Transitar(EstadoImportacao.Importando, "Valide a planilha antes de importar.", EstadoImportacao.Validada);

    /// <summary>A gravação não entrou na fila: a conferência continua valendo.</summary>
    public void DesfazerConfirmacao()
        => Transitar(EstadoImportacao.Validada, "A importação não está em andamento.", EstadoImportacao.Importando);

    public void ConcluirImportacao(int importadas, DateTime agora)
    {
        Transitar(EstadoImportacao.Concluida, "A importação não está em andamento.", EstadoImportacao.Importando);
        Importadas = importadas;
        FinalizadaEm = agora;
    }

    public void Falhar(DateTime agora)
    {
        Transitar(EstadoImportacao.Falhou, "A importação não está em processamento.",
            EstadoImportacao.Validando, EstadoImportacao.Importando);
        FinalizadaEm = agora;
    }

    /// <summary>O job que falhou foi reprocessado: volta à etapa dele.</summary>
    public void Retomar(EstadoImportacao etapa)
    {
        Transitar(etapa, "Só uma importação que falhou pode ser retomada.", EstadoImportacao.Falhou);
        FinalizadaEm = null;
    }

    public void Cancelar(DateTime agora)
    {
        Transitar(EstadoImportacao.Cancelada, "Esta importação não pode mais ser cancelada.",
            EstadoImportacao.Enviada, EstadoImportacao.Validada, EstadoImportacao.Falhou);
        FinalizadaEm = agora;
    }

    public void MarcarConteudoApagado() => ConteudoApagado = true;

    private void Transitar(EstadoImportacao para, string motivo, params ReadOnlySpan<EstadoImportacao> permitidos)
    {
        if (!permitidos.Contains(Estado))
        {
            throw Erro.EstadoInvalido(motivo);
        }

        Estado = para;
        Versao++;
    }
}

/// <summary>Coluna do cabeçalho, com até duas amostras para o operador reconhecê-la.</summary>
public sealed class ImportacaoColuna : EntidadeDeTenant
{
    public const int NomeMaximo = 100;
    public const int AmostraMaxima = 200;

    public ImportacaoColuna(long tenantId, long importacaoId, int posicao, string nome, string? amostra1, string? amostra2)
        : base(tenantId)
    {
        ImportacaoId = importacaoId;
        Posicao = posicao;
        Nome = nome;
        Amostra1 = Cortar(amostra1);
        Amostra2 = Cortar(amostra2);
    }

    private ImportacaoColuna()
    {
    }

    public long ImportacaoId { get; private set; }

    public int Posicao { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public string? Amostra1 { get; private set; }

    public string? Amostra2 { get; private set; }

    private static string? Cortar(string? amostra)
        => amostra is { Length: > AmostraMaxima } ? amostra[..AmostraMaxima] : amostra;
}

public sealed class ImportacaoMapeamento : EntidadeDeTenant
{
    public ImportacaoMapeamento(long tenantId, long importacaoId, CampoImportacao campo, string coluna)
        : base(tenantId)
    {
        ImportacaoId = importacaoId;
        Campo = campo;
        Coluna = coluna;
    }

    private ImportacaoMapeamento()
    {
    }

    public long ImportacaoId { get; private set; }

    public CampoImportacao Campo { get; private set; }

    public string Coluna { get; private set; } = string.Empty;
}

/// <summary>Uma linha conferida: o que veio na planilha e o que será feito com ela.</summary>
public sealed class ImportacaoLinha : EntidadeDeTenant
{
    public const int TextoMaximo = 200;

    private readonly List<ImportacaoMensagem> _mensagens = [];

    public ImportacaoLinha(long tenantId, long importacaoId, LinhaAnalisada analise)
        : base(tenantId)
    {
        var dados = analise.Dados;
        ImportacaoId = importacaoId;
        Linha = dados.Linha;
        Matricula = Cortar(dados.Matricula);
        Nome = Cortar(dados.Nome);
        DataNascimento = analise.DataNascimento;
        UnidadeTexto = Cortar(dados.Unidade);
        TurmaTexto = Cortar(dados.Turma);
        SerieTexto = Cortar(dados.Serie);
        TurnoTexto = Cortar(dados.Turno);
        SituacaoTexto = Cortar(dados.Situacao);
        Resultado = analise.Resultado;
        Acao = analise.Acao;
        AlunoId = analise.AlunoId;
        TurmaId = analise.TurmaId;
        _mensagens.AddRange(analise.Mensagens.Select(m => new ImportacaoMensagem(tenantId, m.Campo, m.Texto)));
    }

    private ImportacaoLinha()
    {
    }

    public long ImportacaoId { get; private set; }

    public int Linha { get; private set; }

    public string? Matricula { get; private set; }

    public string? Nome { get; private set; }

    public DateOnly? DataNascimento { get; private set; }

    public string? UnidadeTexto { get; private set; }

    public string? TurmaTexto { get; private set; }

    public string? SerieTexto { get; private set; }

    public string? TurnoTexto { get; private set; }

    public string? SituacaoTexto { get; private set; }

    public ResultadoLinha Resultado { get; private set; }

    public AcaoLinhaImportacao Acao { get; private set; }

    /// <summary>Aluno a atualizar.</summary>
    public long? AlunoId { get; private set; }

    /// <summary>Turma resolvida na conferência.</summary>
    public long? TurmaId { get; private set; }

    public IReadOnlyCollection<ImportacaoMensagem> Mensagens => _mensagens;

    /// <summary>Pronta sempre entra; aviso entra se o operador não mandou ignorar; erro nunca.</summary>
    public bool Entra(bool ignorarAvisos)
        => Resultado == ResultadoLinha.Pronta || (Resultado == ResultadoLinha.Aviso && !ignorarAvisos);

    private static string? Cortar(string? texto) => texto is { Length: > TextoMaximo } ? texto[..TextoMaximo] : texto;
}

public sealed class ImportacaoMensagem : EntidadeDeTenant
{
    public const int CampoMaximo = 30;
    public const int TextoMaximo = 200;

    public ImportacaoMensagem(long tenantId, string? campo, string texto)
        : base(tenantId)
    {
        Campo = campo;
        Texto = texto;
    }

    private ImportacaoMensagem()
    {
    }

    public long LinhaId { get; private set; }

    public string? Campo { get; private set; }

    public string Texto { get; private set; } = string.Empty;
}
