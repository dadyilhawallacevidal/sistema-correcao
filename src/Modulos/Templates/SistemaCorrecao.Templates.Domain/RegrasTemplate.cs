using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Domain;

/// <summary>Limites do cadastro (contrato, 1.2).</summary>
public static class RegrasTemplate
{
    public const int NomeMinimo = 3;
    public const int NomeMaximo = 100;
    public const int CodigoQrMaximo = 99999;
    public const int QuestoesMaximo = 200;
    public const int AlternativasMinimo = 2;
    public const int AlternativasMaximo = 10;
    public const int MotivoMinimo = 3;
    public const int MotivoMaximo = 300;
    public const int MensagemDeErroMaxima = 300;

    /// <summary>Largura do master normalizado; as coordenadas de layout e posições são nela.</summary>
    public const int LarguraNormalizada = 2480;

    /// <summary>Altura de uma página A4 na largura normalizada; vale enquanto não há layout nem master.</summary>
    public const int AlturaPadrao = 3508;

    public const string VersaoTxtPadrao = "1.2";

    public static readonly IReadOnlyList<string> VersoesTxt =
        ["1.0", "1.1", "1.2", "1.3", "1.4", "discursivo-1.0", "questionario-1.0"];

    /// <summary>Versões em que as quantidades de flags e de código são configuráveis e o cartão pode ser desenhado.</summary>
    public static readonly IReadOnlyList<string> VersoesComPerfil = ["1.0", "1.1", "1.2", "1.3", "1.4"];

    public const string MensagemDoDesenho = "O desenho vale só para templates de prova com versão do txt de 1.0 a 1.4.";

    /// <summary>
    /// A origem do master e as quantidades dependem do tipo e da versão do txt. Cada erro traz o nome da propriedade do
    /// <see cref="Template"/>.
    /// </summary>
    public static IEnumerable<(string Campo, string Mensagem)> ValidarCartao(
        TipoTemplate? tipo, string versaoTxt, bool desenhado, int? qtdFlags, int? qtdCodigoDeficiencia)
    {
        var comPerfil = VersoesComPerfil.Contains(versaoTxt);
        if (desenhado && (tipo != TipoTemplate.Prova || !comPerfil))
        {
            yield return (nameof(Template.OrigemMaster), MensagemDoDesenho);
        }

        if (qtdFlags is { } flags)
        {
            if (!comPerfil)
            {
                yield return (nameof(Template.QtdFlags), "Esta versão do txt não aceita quantidade de flags.");
            }
            else if (flags is < 0 or > PerfilDeVersao.FlagsMaximo)
            {
                yield return (nameof(Template.QtdFlags), $"Use de 0 a {PerfilDeVersao.FlagsMaximo}.");
            }
        }

        if (qtdCodigoDeficiencia is { } codigo)
        {
            if (!comPerfil)
            {
                yield return (
                    nameof(Template.QtdCodigoDeficiencia), "Esta versão do txt não aceita quantidade de letras do código.");
                yield break;
            }

            var porLinha = PerfilDeVersao.Da(versaoTxt).PorLinha;
            if (codigo is < 0 or > PerfilDeVersao.CodigoMaximo || codigo % porLinha != 0)
            {
                yield return (
                    nameof(Template.QtdCodigoDeficiencia),
                    $"Use de 0 a {PerfilDeVersao.CodigoMaximo}, em múltiplos de {porLinha}.");
            }
        }
    }
}
