using FluentValidation;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Validacao;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application.Validators;

internal static class Regras
{
    public const string MensagemVersao = "Informe a versão do cartão.";
    public const string MensagemMotivo = "Informe o motivo, com 3 a 500 caracteres.";

    public static bool MotivoAceito(string? motivo)
        => motivo?.Trim().Length is >= 3 and <= Revisao.MotivoMaximo;
}

public sealed class ReprocessarLoteRequestValidator : AbstractValidator<ReprocessarLoteRequest>
{
    public static readonly IReadOnlyCollection<EstadoCartao> Estados =
    [
        EstadoCartao.Erro, EstadoCartao.NaoIdentificado, EstadoCartao.RequerRevisao, EstadoCartao.Duplicado, EstadoCartao.Lido,
    ];

    public ReprocessarLoteRequestValidator()
    {
        RuleFor(x => x.Apenas)
            .Must(a => a is { Count: > 0 } && a.All(Estados.Contains))
            .WithMessage($"Escolha um ou mais destes estados: {string.Join(", ", Estados)}.");
        RuleFor(x => x.Motivo).Must(Regras.MotivoAceito).WithMessage(Regras.MensagemMotivo);
    }
}

public sealed class DecisaoRequestValidator : AbstractValidator<DecisaoRequest>
{
    public DecisaoRequestValidator()
    {
        RuleFor(x => x.Acao).NotNull().WithMessage("Informe a ação.").IsInEnum().WithMessage("Ação desconhecida.");
        RuleFor(x => x.Versao).NotNull().WithMessage(Regras.MensagemVersao);
        RuleFor(x => x.Letra)
            .Must(l => l is { Length: 1 }).WithMessage("Informe a letra.")
            .When(x => x.Acao == AcaoDecisao.Corrigir);
    }
}

public sealed class FlagsRequestValidator : AbstractValidator<FlagsRequest>
{
    public FlagsRequestValidator()
    {
        RuleFor(x => x.Flags).Must(f => f is { Count: > 0 }).WithMessage("Informe ao menos um campo do quadro.");
        RuleFor(x => x.Versao).NotNull().WithMessage(Regras.MensagemVersao);
    }
}

public sealed class VersaoRequestValidator : AbstractValidator<VersaoRequest>
{
    public VersaoRequestValidator() => RuleFor(x => x.Versao).NotNull().WithMessage(Regras.MensagemVersao);
}

public sealed class IdentificarRequestValidator : AbstractValidator<IdentificarRequest>
{
    public IdentificarRequestValidator()
    {
        RuleFor(x => x.SimuladoId).NotNull().WithMessage("Informe o simulado.");
        RuleFor(x => x.AlunoId).NotNull().WithMessage("Informe o aluno.");
        RuleFor(x => x.Versao).NotNull().WithMessage(Regras.MensagemVersao);
    }
}

public sealed class DescartarRequestValidator : AbstractValidator<DescartarRequest>
{
    public DescartarRequestValidator()
    {
        RuleFor(x => x.Motivo).Must(Regras.MotivoAceito).WithMessage(Regras.MensagemMotivo);
        RuleFor(x => x.Versao).NotNull().WithMessage(Regras.MensagemVersao);
    }
}

public sealed class ReprocessarCartaoRequestValidator : AbstractValidator<ReprocessarCartaoRequest>
{
    public ReprocessarCartaoRequestValidator()
        => RuleFor(x => x.Motivo).Must(Regras.MotivoAceito).WithMessage(Regras.MensagemMotivo);
}

public sealed class FiltroDeLotesRequestValidator : ValidadorDeListagem<FiltroDeLotesRequest>
{
    public FiltroDeLotesRequestValidator()
        : base("criadoEm")
        => RuleFor(x => x.Ate)
            .Must((filtro, ate) => ate >= filtro.De).WithMessage("A data final é anterior à inicial.")
            .When(x => x.De is not null && x.Ate is not null);
}

public sealed class FiltroDeCartoesRequestValidator : ValidadorDeListagem<FiltroDeCartoesRequest>
{
    public FiltroDeCartoesRequestValidator()
        : base("numero")
    {
    }
}

public sealed class FiltroDeAlertasRequestValidator : ValidadorDeListagem<FiltroDeAlertasRequest>
{
    public FiltroDeAlertasRequestValidator()
        : base("cartaoNumero")
    {
    }
}
