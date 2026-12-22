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
