using System.Globalization;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Avaliacoes.Domain;

public enum CampoDoGabarito
{
    Gabarito,
    Peso,
    Anulada,
    Disciplina,
    Assunto,
}

public sealed record MudancaDeQuestao(CampoDoGabarito Campo, string? ValorAnterior, string? ValorNovo);

/// <summary>
/// Alteração de questão (RN-18). Só inserção. Aponta para a prova e o número (não para a linha da
/// questão), para sobreviver à substituição do gabarito em rascunho.
/// </summary>
public sealed class ProvaQuestaoHistorico : EntidadeDeTenant
{
    public const int MotivoMinimo = 3;
    public const int MotivoMaximo = 500;

    private ProvaQuestaoHistorico()
    {
    }

    public ProvaQuestaoHistorico(
        long tenantId, long provaId, int numero, MudancaDeQuestao mudanca, string motivo, long usuarioId, DateTime em)
        : base(tenantId)
    {
        ProvaId = provaId;
        Numero = numero;
        Campo = mudanca.Campo;
        ValorAnterior = mudanca.ValorAnterior;
        ValorNovo = mudanca.ValorNovo;
        Motivo = motivo;
        UsuarioId = usuarioId;
        Em = em;
    }

    public long ProvaId { get; private set; }

    public int Numero { get; private set; }

    public CampoDoGabarito Campo { get; private set; }

    public string? ValorAnterior { get; private set; }

    public string? ValorNovo { get; private set; }

    public string Motivo { get; private set; } = string.Empty;

    public long UsuarioId { get; private set; }

    public DateTime Em { get; private set; }

    /// <summary>Diferenças entre duas versões da mesma questão, já como texto.</summary>
    public static IReadOnlyList<MudancaDeQuestao> Comparar(DadosDaQuestao antes, DadosDaQuestao depois)
    {
        List<MudancaDeQuestao> mudancas = [];

        void Anotar(CampoDoGabarito campo, string? anterior, string? novo)
        {
            if (!string.Equals(anterior, novo, StringComparison.Ordinal))
            {
                mudancas.Add(new(campo, anterior, novo));
            }
        }

        Anotar(CampoDoGabarito.Gabarito, antes.Gabarito?.ToString(), depois.Gabarito?.ToString());
        Anotar(CampoDoGabarito.Peso, Texto(antes.Peso), Texto(depois.Peso));
        Anotar(CampoDoGabarito.Anulada, Texto(antes.Anulada), Texto(depois.Anulada));
        Anotar(CampoDoGabarito.Disciplina, antes.Disciplina, depois.Disciplina);
        Anotar(CampoDoGabarito.Assunto, antes.Assunto, depois.Assunto);
        return mudancas;
    }

    private static string? Texto(decimal? peso) => peso?.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Texto(bool anulada) => anulada ? "Sim" : "Não";
}
