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
}
