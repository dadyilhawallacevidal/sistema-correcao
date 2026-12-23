namespace SistemaCorrecao.Templates.Domain;

/// <summary>
/// Flags e código de deficiência de um cartão. A tabela por versão do <c>.txt</c> repete a de
/// <c>OpcoesAgrupamento.ParaVersao</c> do motor (um teste compara as duas); o nome das flags importa porque a
/// correção decide por ele quem não é corrigido.
/// </summary>
/// <param name="Flags">Nomes das flags, de cima para baixo.</param>
/// <param name="LetrasCodigo">Letras do código de deficiência, na ordem de leitura; vazio = cartão sem código.</param>
/// <param name="PorLinha">Bolhas do código por linha.</param>
public sealed record PerfilDeVersao(IReadOnlyList<string> Flags, string LetrasCodigo, int PorLinha)
{
    public const int FlagsMaximo = 8;
    public const int CodigoMaximo = 12;

    private const string Letras = "ABCDEFGHIJKL";

    private static readonly string[] FlagsDoPadrao = ["ausente", "deficiente", "abandono", "transferido"];

    /// <summary>As linhas do código são todas cheias (o motor só reconhece linhas completas).</summary>
    public bool LinhasDeCodigoCompletas => LetrasCodigo.Length % PorLinha == 0;

    /// <summary>Perfil da versão; versão desconhecida vale a <see cref="RegrasTemplate.VersaoTxtPadrao"/>.</summary>
    public static PerfilDeVersao Da(string versaoTxt) => versaoTxt switch
    {
        "1.0" => new(["ausente", "presenteNaoRespondeu", "respondeuNaoCartao", "professorTransferido"], string.Empty, 5),
        "1.1" => new(["ausente", "presenteNaoRespondeu"], string.Empty, 5),
        "1.3" => new(FlagsDoPadrao, Letras, 6),
        "1.4" => new(["ausente", "laudadoNaoRealizou", "laudadoRealizou", "transferido"], string.Empty, 5),
        "discursivo-1.0" => new(
            [
                "dia1.ausente", "dia1.deficiente", "dia1.abandono", "dia1.transferido",
                "dia2.ausente", "dia2.deficiente", "dia2.abandono", "dia2.transferido",
            ],
            Letras[..10], 10),
        "questionario-1.0" => new(FlagsDoPadrao, string.Empty, 5),
        _ => new(FlagsDoPadrao, Letras[..10], 5),
    };

    /// <summary>
    /// O perfil da versão com as quantidades do cadastro: os primeiros nomes de flag (faltando, <c>flag{i}</c>, com
    /// i = posição a partir de 1) e as primeiras letras do código. Sem valor, o da versão.
    /// </summary>
    public static PerfilDeVersao PerfilEfetivo(string versaoTxt, int? qtdFlags, int? qtdCodigoDeficiencia)
    {
        var versao = Da(versaoTxt);
        var flags = qtdFlags is not { } quantidade
            ? versao.Flags
            : [.. Enumerable.Range(0, quantidade).Select(i => i < versao.Flags.Count ? versao.Flags[i] : $"flag{i + 1}")];
        var letras = qtdCodigoDeficiencia is { } codigo ? Letras[..codigo] : versao.LetrasCodigo;
        return new PerfilDeVersao(flags, letras, versao.PorLinha);
    }
}
