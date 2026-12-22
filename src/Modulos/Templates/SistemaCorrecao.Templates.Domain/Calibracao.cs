using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Domain;

/// <summary>
/// Os parâmetros da leitura que o cliente ajusta, com os nomes das <c>OpcoesLeitura</c> do motor;
/// <c>null</c> mantém o padrão do motor (contrato, 6.3).
/// </summary>
public sealed record ValoresCalibracao(
    decimal? LimiarMarcada,
    decimal? LimiarBranco,
    decimal? RazaoRasura,
    int? NivelTintaSolida,
    bool? DetectarMarcaForaDaBolha)
{
    public static ValoresCalibracao Padroes { get; } = new(null, null, null, null, null);
}

/// <summary>Faixas e ordem dos limiares (contrato, 1.2). As chaves dos erros são os campos da API.</summary>
public static class RegrasCalibracao
{
    public const decimal LimiarMarcadaPadrao = 0.65m;
    public const decimal LimiarDuvidosoPadrao = 0.45m;
    public const decimal RazaoRasuraPadrao = 0.85m;
    public const int NivelTintaSolidaPadrao = 128;
    public const bool DetectarMarcaPadrao = true;

    public static IReadOnlyDictionary<string, string> Validar(ValoresCalibracao valores)
    {
        Dictionary<string, string> erros = [];
        Faixa(erros, "limiarMarcada", valores.LimiarMarcada, 0.30m, 0.95m);
        Faixa(erros, "limiarDuvidoso", valores.LimiarBranco, 0.10m, 0.90m);
        Faixa(erros, "razaoRasura", valores.RazaoRasura, 0.50m, 1.00m);
        if (valores.NivelTintaSolida is < 0 or > 255)
        {
            erros["nivelTintaSolida"] = "Use um valor de 0 a 255.";
        }

        if ((valores.LimiarBranco ?? LimiarDuvidosoPadrao) >= (valores.LimiarMarcada ?? LimiarMarcadaPadrao))
        {
            erros.TryAdd("limiarDuvidoso", "Deve ser menor que o limiar de marcada.");
        }

        return erros;
    }

    private static void Faixa(Dictionary<string, string> erros, string campo, decimal? valor, decimal minimo, decimal maximo)
    {
        if (valor is not { } v)
        {
            return;
        }

        if (v < minimo || v > maximo)
        {
            erros[campo] = FormattableString.Invariant($"Use um valor de {minimo} a {maximo}.");
        }
        else if (decimal.Round(v, 3) != v)
        {
            erros[campo] = "Use no máximo 3 casas decimais.";
        }
    }
}

/// <summary>Uma versão imutável da calibração (<c>template_calibracao</c>); alterar cria outra.</summary>
public sealed class CalibracaoTemplate : EntidadeDeTenant
{
    private CalibracaoTemplate()
    {
    }

    public CalibracaoTemplate(long templateId, int versao, ValoresCalibracao valores)
    {
        TemplateId = templateId;
        Versao = versao;
        Valores = valores;
    }

    public long TemplateId { get; private set; }

    public int Versao { get; private set; }

    public ValoresCalibracao Valores { get; private set; } = ValoresCalibracao.Padroes;
}
