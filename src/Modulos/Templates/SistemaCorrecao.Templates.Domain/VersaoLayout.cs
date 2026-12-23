using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Domain;

/// <summary>O que a extração (ou a carga inicial) apurou da geometria.</summary>
public sealed record ResumoLayout(
    int Largura,
    int Altura,
    int QtdQuestoes,
    int QtdAlternativas,
    int QtdFlags,
    int QtdCodigoDeficiencia,
    int CirculosIgnorados,
    Area Qr);

/// <summary>Chaves no armazenamento: a geometria é o documento do motor, guardado como arquivo.</summary>
/// <param name="Layout">Chave do <c>layout.json</c>.</param>
/// <param name="Referencia">Chave da referência de alinhamento.</param>
/// <param name="Hash">SHA-256 do <c>layout.json</c>.</param>
/// <param name="HashDoMaster">SHA-256 do master de onde saiu a geometria; nulo sem master (carga inicial).</param>
public sealed record ArquivosDoLayout(string Layout, string Referencia, string Hash, string? HashDoMaster);

/// <summary>
/// Aviso de conferência de uma versão desenhada. Impedem publicar o <c>alinhamento-fraco</c> e os marcados como
/// <paramref name="Bloqueante"/>. As coordenadas são pontos do master; linhas antigas não têm a marca (falso).
/// </summary>
public sealed record AvisoDeLayout(
    string Codigo, string Mensagem, string? ElementoId = null, int? X = null, int? Y = null, bool Bloqueante = false);

/// <summary>Uma versão do layout de um template (<c>template_layout</c>). Publicada é imutável (RN-34).</summary>
public sealed class VersaoLayout : EntidadeDeTenant
{
    private VersaoLayout()
    {
    }

    private VersaoLayout(long templateId, int versao, SituacaoLayout situacao, OrigemLayout origem, string motivo, Area qr)
    {
        TemplateId = templateId;
        Versao = versao;
        Situacao = situacao;
        Origem = origem;
        Motivo = motivo.Trim();
        DefinirQr(qr);
    }

    public long TemplateId { get; private set; }

    public int Versao { get; private set; }

    public SituacaoLayout Situacao { get; private set; }

    public OrigemLayout Origem { get; private set; }

    public string Motivo { get; private set; } = string.Empty;

    public int Largura { get; private set; }

    public int Altura { get; private set; }

    public int QtdQuestoes { get; private set; }

    public int QtdAlternativas { get; private set; }

    public int QtdFlags { get; private set; }

    public int QtdCodigoDeficiencia { get; private set; }

    public int CirculosIgnorados { get; private set; }

    /// <summary>O resumo confere com o cadastro; só assim publica.</summary>
    public bool Consistente { get; private set; }

    public int QrX { get; private set; }

    public int QrY { get; private set; }

    public int QrLargura { get; private set; }

    public int QrAltura { get; private set; }

    public string? ArquivoLayout { get; private set; }

    public string? ArquivoReferencia { get; private set; }

    public string? Hash { get; private set; }

    /// <summary>SHA-256 do master de onde a geometria foi extraída.</summary>
    public string? MasterHash { get; private set; }

    public DateTime? PublicadoEm { get; private set; }

    public long? PublicadoPor { get; private set; }

    /// <summary>Motivo da falha da extração, sem dado pessoal.</summary>
    public string? MensagemDeErro { get; private set; }

    /// <summary>Divergências da conferência do master desenhado; vazio nas demais origens.</summary>
    public IReadOnlyList<AvisoDeLayout> Avisos { get; private set; } = [];

    /// <summary>O desenho veio da conversão de um layout existente.</summary>
    public bool Importado { get; private set; }

    /// <summary>Revisão do desenho fotografada (só origem <see cref="OrigemLayout.Desenho"/>).</summary>
    public int? DesenhoRevisao { get; private set; }

    public Area Qr => new(QrX, QrY, QrLargura, QrAltura);

    /// <summary>Há arquivos de geometria (extração concluída).</summary>
    public bool TemGeometria => ArquivoLayout is not null && Situacao is not (SituacaoLayout.Extraindo or SituacaoLayout.Falhou);

    public static VersaoLayout Extracao(long templateId, int versao, string motivo, Area qr)
        => new(templateId, versao, SituacaoLayout.Extraindo, OrigemLayout.Extracao, motivo, qr);

    /// <summary>Versão gerada a partir do desenho; segue o mesmo ciclo da extração.</summary>
    public static VersaoLayout Desenho(long templateId, int versao, string motivo, Area qr, int desenhoRevisao, bool importado)
        => new(templateId, versao, SituacaoLayout.Extraindo, OrigemLayout.Desenho, motivo, qr)
        {
            DesenhoRevisao = desenhoRevisao,
            Importado = importado,
        };

    /// <summary>Layout embutido do motor, já publicado (contrato, item 35).</summary>
    public static VersaoLayout CargaInicial(
        Template template, ResumoLayout resumo, ArquivosDoLayout arquivos, DateTime agora, long usuarioId)
    {
        var layout = new VersaoLayout(
            template.Id, 1, SituacaoLayout.Publicada, OrigemLayout.CargaInicial, "Carga inicial", resumo.Qr);
        layout.Aplicar(resumo, arquivos, template);
        layout.PublicadoEm = agora;
        layout.PublicadoPor = usuarioId;
        return layout;
    }

    /// <summary>Reprocessamento do job: só de uma extração que falhou.</summary>
    public void ReiniciarExtracao()
    {
        if (Situacao != SituacaoLayout.Falhou)
        {
            throw Erro.EstadoInvalido("Só uma extração que falhou pode ser refeita.");
        }

        Situacao = SituacaoLayout.Extraindo;
        MensagemDeErro = null;
        Avisos = [];
    }

    public void ConcluirExtracao(
        ResumoLayout resumo, ArquivosDoLayout arquivos, Template template, IReadOnlyList<AvisoDeLayout>? avisos = null)
    {
        ExigirExtraindo();
        Aplicar(resumo, arquivos, template);
        Avisos = [.. avisos ?? []];
        Situacao = SituacaoLayout.Rascunho;
    }

    public void Falhar(string mensagem)
    {
        ExigirExtraindo();
        Situacao = SituacaoLayout.Falhou;
        Consistente = false;
        MensagemDeErro = mensagem.Length > RegrasTemplate.MensagemDeErroMaxima
            ? mensagem[..RegrasTemplate.MensagemDeErroMaxima]
            : mensagem;
    }

    /// <summary>Por que o layout não confere com o cadastro (ou por que falhou).</summary>
    public IReadOnlyList<string> Divergencias(Template template)
    {
        if (Situacao == SituacaoLayout.Falhou)
        {
            return [MensagemDeErro ?? "A extração falhou."];
        }

        if (ArquivoLayout is null)
        {
            return [];
        }

        List<string> divergencias = [];
        if (QtdQuestoes != template.QtdQuestoes)
        {
            divergencias.Add($"Cadastro tem {template.QtdQuestoes} questões; o layout tem {QtdQuestoes}.");
        }

        if (QtdAlternativas != template.QtdAlternativas)
        {
            divergencias.Add($"Cadastro tem {template.QtdAlternativas} alternativas; o layout tem {QtdAlternativas}.");
        }

        // Versão desenhada confere sempre com o valor efetivo; as demais, só quando o cadastro informa.
        var perfil = Origem == OrigemLayout.Desenho ? template.PerfilEfetivo() : null;
        if ((perfil?.Flags.Count ?? template.QtdFlags) is { } flags && flags != QtdFlags)
        {
            divergencias.Add($"Cadastro tem {flags} flags; o layout tem {QtdFlags}.");
        }

        if ((perfil?.LetrasCodigo.Length ?? template.QtdCodigoDeficiencia) is { } codigo && codigo != QtdCodigoDeficiencia)
        {
            divergencias.Add($"Cadastro tem {codigo} letras de código de deficiência; o layout tem {QtdCodigoDeficiencia}.");
        }

        return divergencias;
    }

    /// <summary>Refaz <see cref="Consistente"/> quando o cadastro muda antes da primeira publicação.</summary>
    public void Reavaliar(Template template) => Consistente = TemGeometria && Divergencias(template).Count == 0;

    public void Publicar(Template template, DateTime agora, long usuarioId)
    {
        if (Situacao != SituacaoLayout.Rascunho || Divergencias(template).Count > 0)
        {
            throw Erro.EstadoInvalido("Só um rascunho consistente pode ser publicado.");
        }

        ExigirSemBloqueios();
        if (MasterHash != template.MasterHash)
        {
            throw Erro.EstadoInvalido(
                "O master mudou depois desta extração.", "Extraia o layout de novo a partir do master atual.");
        }

        Situacao = SituacaoLayout.Publicada;
        PublicadoEm = agora;
        PublicadoPor = usuarioId;
        Consistente = true;
    }

    /// <summary>Códigos dos avisos que impedem publicar; a lista de versões os mostra sem abrir cada uma.</summary>
    public IReadOnlyList<string> Bloqueios => [.. AvisosQueBloqueiam().Select(a => a.Codigo).Distinct()];

    /// <summary>
    /// A versão fica em rascunho, com os avisos, e não é publicada: sem estrutura além das bolhas
    /// (<c>alinhamento-fraco</c>, com prioridade) a leitura pode deslocar as questões; a conferência bloqueante
    /// (<c>conferencia-reprovada</c>) vale para o desenho com fundo, marca d'água ou imagem.
    /// </summary>
    public void ExigirSemBloqueios()
    {
        if (Bloqueios.Contains(CodigosDeAviso.AlinhamentoFraco))
        {
            throw Erro.AlinhamentoFraco();
        }

        if (AvisosQueBloqueiam().Select(a => a.Mensagem).Distinct().ToList() is { Count: > 0 } mensagens)
        {
            throw Erro.ConferenciaReprovada(mensagens);
        }
    }

    private IEnumerable<AvisoDeLayout> AvisosQueBloqueiam()
        => Avisos.Where(a => a.Bloqueante || a.Codigo == CodigosDeAviso.AlinhamentoFraco);

    /// <summary>
    /// Rascunho cuja geometria não é a do master atual do template. O desenhado nunca é: ele leva o próprio master, que
    /// só passa a ser o do template na publicação.
    /// </summary>
    public bool SuperadoPeloMaster(Template template)
        => Situacao == SituacaoLayout.Rascunho && Origem != OrigemLayout.Desenho && MasterHash != template.MasterHash;

    /// <summary>A trava da única publicada de um template ativo é da aplicação (depende do template).</summary>
    public void Arquivar()
    {
        if (Situacao is not (SituacaoLayout.Publicada or SituacaoLayout.Rascunho))
        {
            throw Erro.EstadoInvalido("Esta versão não pode ser arquivada.");
        }

        Situacao = SituacaoLayout.Arquivada;
    }

    private void ExigirExtraindo()
    {
        if (Situacao != SituacaoLayout.Extraindo)
        {
            throw Erro.EstadoInvalido("Não há extração em andamento nesta versão.");
        }
    }

    private void Aplicar(ResumoLayout resumo, ArquivosDoLayout arquivos, Template template)
    {
        Largura = resumo.Largura;
        Altura = resumo.Altura;
        QtdQuestoes = resumo.QtdQuestoes;
        QtdAlternativas = resumo.QtdAlternativas;
        QtdFlags = resumo.QtdFlags;
        QtdCodigoDeficiencia = resumo.QtdCodigoDeficiencia;
        CirculosIgnorados = resumo.CirculosIgnorados;
        DefinirQr(resumo.Qr);
        (ArquivoLayout, ArquivoReferencia, Hash, MasterHash) =
            (arquivos.Layout, arquivos.Referencia, arquivos.Hash, arquivos.HashDoMaster);
        Consistente = Divergencias(template).Count == 0;
    }

    private void DefinirQr(Area qr) => (QrX, QrY, QrLargura, QrAltura) = (qr.X, qr.Y, qr.Largura, qr.Altura);
}
