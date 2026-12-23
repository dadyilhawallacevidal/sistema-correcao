using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Templates.Domain;

/// <summary>Cadastro de um modelo de cartão do cliente.</summary>
public sealed class Template : EntidadeDeTenant
{
    private Template()
    {
    }

    public Template(TipoTemplate tipo, int codigoQr, string nome, int qtdQuestoes, int qtdAlternativas, string? versaoTxt)
    {
        Tipo = tipo;
        CodigoQr = codigoQr;
        Nome = nome.Trim();
        QtdQuestoes = qtdQuestoes;
        QtdAlternativas = qtdAlternativas;
        VersaoTxt = versaoTxt;
    }

    public TipoTemplate Tipo { get; private set; }

    public int CodigoQr { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public int QtdQuestoes { get; private set; }

    public int QtdAlternativas { get; private set; }

    /// <summary>Nulo = <see cref="RegrasTemplate.VersaoTxtPadrao"/>.</summary>
    public string? VersaoTxt { get; private set; }

    public string VersaoTxtEfetiva => VersaoTxt ?? RegrasTemplate.VersaoTxtPadrao;

    public SituacaoTemplate Situacao { get; private set; } = SituacaoTemplate.Rascunho;

    public string? ArquivoMaster { get; private set; }

    public int? MasterLargura { get; private set; }

    public int? MasterAltura { get; private set; }

    public string? MasterHash { get; private set; }

    /// <summary>Momento da primeira publicação de layout: depois dele só o nome muda.</summary>
    public DateTime? PrimeiraPublicacaoEm { get; private set; }

    public bool TemMaster => ArquivoMaster is not null;

    public OrigemDoMaster OrigemMaster { get; private set; } = OrigemDoMaster.Arquivo;

    /// <summary>Flags do cartão; nulo = padrão da <see cref="VersaoTxtEfetiva"/>.</summary>
    public int? QtdFlags { get; private set; }

    /// <summary>Letras do código de deficiência; nulo = padrão da <see cref="VersaoTxtEfetiva"/>.</summary>
    public int? QtdCodigoDeficiencia { get; private set; }

    /// <summary>Flags e código efetivos do cartão (versão do <c>.txt</c> com as quantidades do cadastro).</summary>
    public PerfilDeVersao PerfilEfetivo() => PerfilDeVersao.PerfilEfetivo(VersaoTxtEfetiva, QtdFlags, QtdCodigoDeficiencia);

    /// <summary>
    /// O nome é sempre editável; os demais campos, só antes da primeira publicação e sem uso em prova
    /// (contrato, item 21).
    /// </summary>
    public void Atualizar(
        TipoTemplate tipo, int codigoQr, string nome, int qtdQuestoes, int qtdAlternativas, string? versaoTxt, bool emUso)
    {
        // Versão omitida e versão padrão informada são o mesmo valor.
        var mudaEstrutura = tipo != Tipo || codigoQr != CodigoQr || qtdQuestoes != QtdQuestoes
            || qtdAlternativas != QtdAlternativas
            || (versaoTxt ?? RegrasTemplate.VersaoTxtPadrao) != VersaoTxtEfetiva;
        if (mudaEstrutura && (PrimeiraPublicacaoEm is not null || emUso))
        {
            throw Erro.EstadoInvalido(
                "Depois de publicado ou em uso, só o nome pode mudar.",
                "O template já teve um layout publicado ou é usado por uma prova.");
        }

        Tipo = tipo;
        CodigoQr = codigoQr;
        Nome = nome.Trim();
        QtdQuestoes = qtdQuestoes;
        QtdAlternativas = qtdAlternativas;
        VersaoTxt = versaoTxt;
    }

    /// <summary>
    /// Origem do master e quantidades de flags e de letras do código (editor de layout master). Antes da primeira
    /// publicação e sem uso, o pedido substitui os valores (nulo = padrão da versão, exceto o código de um cartão
    /// desenhado, que nasce 0). Depois, a quantidade omitida mantém a gravada e um valor efetivo diferente é recusado.
    /// A origem pode mudar depois de publicado, nunca em uso.
    /// </summary>
    public void ConfigurarCartao(OrigemDoMaster origemMaster, int? qtdFlags, int? qtdCodigoDeficiencia, bool emUso)
    {
        ValidarCartao(origemMaster, qtdFlags, qtdCodigoDeficiencia);
        if (origemMaster != OrigemMaster && emUso)
        {
            throw Erro.EstadoInvalido("Template em uso não troca a origem do master.");
        }

        if (PrimeiraPublicacaoEm is null && !emUso)
        {
            QtdFlags = qtdFlags;
            QtdCodigoDeficiencia = qtdCodigoDeficiencia ?? (origemMaster == OrigemDoMaster.Desenho ? 0 : null);
        }
        else
        {
            var atual = PerfilEfetivo();
            if ((qtdFlags is { } flags && flags != atual.Flags.Count)
                || (qtdCodigoDeficiencia is { } codigo && codigo != atual.LetrasCodigo.Length))
            {
                throw Erro.EstadoInvalido(
                    "Depois de publicado ou em uso, as quantidades de flags e de código não mudam.",
                    "O template já teve um layout publicado ou é usado por uma prova.");
            }
        }

        OrigemMaster = origemMaster;
    }

    /// <summary>A operação só vale para a origem atual do master.</summary>
    public void ExigirOrigem(OrigemDoMaster origem)
    {
        if (OrigemMaster != origem)
        {
            throw Erro.EstadoInvalido(OrigemMaster == OrigemDoMaster.Desenho
                ? "O cartão deste template é desenhado no sistema."
                : "O cartão deste template é enviado como arquivo.");
        }
    }

    private void ValidarCartao(OrigemDoMaster origemMaster, int? qtdFlags, int? qtdCodigoDeficiencia)
    {
        Dictionary<string, string[]> erros = [];
        var comPerfil = RegrasTemplate.VersoesComPerfil.Contains(VersaoTxtEfetiva);
        if (origemMaster == OrigemDoMaster.Desenho && (Tipo != TipoTemplate.Prova || !comPerfil))
        {
            erros["origemMaster"] = ["O desenho vale só para templates de prova com versão do txt de 1.0 a 1.4."];
        }

        if (!comPerfil)
        {
            if (qtdFlags is not null)
            {
                erros["qtdFlags"] = ["Esta versão do txt não aceita quantidade de flags."];
            }

            if (qtdCodigoDeficiencia is not null)
            {
                erros["qtdCodigoDeficiencia"] = ["Esta versão do txt não aceita quantidade de letras do código."];
            }
        }
        else
        {
            if (qtdFlags is < 0 or > PerfilDeVersao.FlagsMaximo)
            {
                erros["qtdFlags"] = [$"Use de 0 a {PerfilDeVersao.FlagsMaximo}."];
            }

            var porLinha = PerfilDeVersao.Da(VersaoTxtEfetiva).PorLinha;
            if (qtdCodigoDeficiencia is { } codigo && (codigo is < 0 or > PerfilDeVersao.CodigoMaximo || codigo % porLinha != 0))
            {
                erros["qtdCodigoDeficiencia"] = [$"Use de 0 a {PerfilDeVersao.CodigoMaximo}, em múltiplos de {porLinha}."];
            }
        }

        if (erros.Count > 0)
        {
            throw Erro.Validacao(erros);
        }
    }

    /// <summary>Um template em uso que já tem master não o troca (contrato, item 22).</summary>
    public void ExigirTrocaDeMaster(bool emUso)
    {
        if (emUso && TemMaster)
        {
            throw Erro.EstadoInvalido("Template em uso não troca o master.");
        }
    }

    public void DefinirMaster(string chave, int largura, int altura, string hash)
    {
        ArquivoMaster = chave;
        MasterLargura = largura;
        MasterAltura = altura;
        MasterHash = hash;
    }

    public void RegistrarPublicacao(DateTime agora) => PrimeiraPublicacaoEm ??= agora;

    public void Ativar(bool temLayoutPublicado)
    {
        if (Situacao == SituacaoTemplate.Ativo)
        {
            throw Erro.EstadoInvalido("O template já está ativo.");
        }

        if (!temLayoutPublicado)
        {
            throw Erro.EstadoInvalido("Publique um layout antes de ativar.");
        }

        Situacao = SituacaoTemplate.Ativo;
    }

    public void Arquivar()
    {
        if (Situacao == SituacaoTemplate.Arquivado)
        {
            throw Erro.EstadoInvalido("O template já está arquivado.");
        }

        Situacao = SituacaoTemplate.Arquivado;
    }
}
