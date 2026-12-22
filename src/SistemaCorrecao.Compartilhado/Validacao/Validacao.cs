using System.Text.RegularExpressions;
using FluentValidation;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Compartilhado.Validacao;

public static partial class EmailHelper
{
    public const int Maximo = 254;

    [GeneratedRegex(@"\A[^@\s]+@[^@\s.]+(\.[^@\s.]+)+\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex Formato();

    public static bool Valido(string? email) => email is { Length: <= Maximo } && Formato().IsMatch(email.Trim());
}

/// <summary>Regras comuns das listagens: página, tamanho e campo de ordenação permitido.</summary>
public abstract class ValidadorDeListagem<T> : AbstractValidator<T>
    where T : ParametrosListagem
{
    protected ValidadorDeListagem(params string[] ordenaveis)
    {
        RuleFor(x => x.Pagina).GreaterThanOrEqualTo(1).WithMessage("A página começa em 1.");
        RuleFor(x => x.Tamanho)
            .InclusiveBetween(1, ParametrosListagem.TamanhoMaximo)
            .WithMessage($"O tamanho deve ficar entre 1 e {ParametrosListagem.TamanhoMaximo}.");
        RuleFor(x => x.Ordenar)
            .Must(ordenar => string.IsNullOrWhiteSpace(ordenar)
                || ordenaveis.Contains(ordenar.Trim().StartsWith('-') ? ordenar.Trim()[1..] : ordenar.Trim()))
            .WithMessage($"Ordene por um destes campos: {string.Join(", ", ordenaveis)}.");
    }
}
