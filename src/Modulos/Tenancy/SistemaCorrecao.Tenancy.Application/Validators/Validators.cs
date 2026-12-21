using FluentValidation;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Validacao;
using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Tenancy.Application.Validators;

internal static class RegrasRequest
{
    public const string MensagemNome = "O nome deve ter entre 3 e 150 caracteres.";
    public const string MensagemSlug = "O slug deve ter de 3 a 50 letras minúsculas, números e hífens.";
    public const string MensagemDominio = "Informe um domínio válido, sem protocolo e sem caminho.";

    public static bool DominioAceito(string? dominio)
        => TextoHelper.OpcionalMinusculo(dominio) is not { } texto || RegrasTenancy.DominioValido(texto);

    public static bool CorAceita(string? cor) => TextoHelper.Opcional(cor) is not { } texto || Cor.EhValida(texto);

    public static bool ContrasteAceito(string? cor)
        => TextoHelper.Opcional(cor) is not { } texto || !Cor.EhValida(texto) || Cor.ServeComoPrimaria(texto);
}

public sealed class TemaRequestValidator : AbstractValidator<TemaRequest>
{
    public TemaRequestValidator()
    {
        RuleFor(x => x.CorPrimaria)
            .Must(RegrasRequest.CorAceita).WithMessage("Use o formato #RRGGBB.")
            .Must(RegrasRequest.ContrasteAceito).WithMessage("Contraste com texto branco abaixo de 4,5:1.");
        RuleFor(x => x.CorSecundaria).Must(RegrasRequest.CorAceita).WithMessage("Use o formato #RRGGBB.");
    }
}

public sealed class CriarEmpresaRequestValidator : AbstractValidator<CriarEmpresaRequest>
{
    public CriarEmpresaRequestValidator()
    {
        RuleFor(x => x.Nome).Must(RegrasTenancy.NomeValido).WithMessage(RegrasRequest.MensagemNome);
        RuleFor(x => x.Slug).Must(RegrasTenancy.SlugValido).WithMessage(RegrasRequest.MensagemSlug);
        RuleFor(x => x.Dominio).Must(RegrasRequest.DominioAceito).WithMessage(RegrasRequest.MensagemDominio);
        RuleFor(x => x.EmailRemetente)
            .Must(e => e is null || EmailHelper.Valido(e)).WithMessage("Informe um e-mail válido.");
        RuleFor(x => x.Tema!).SetValidator(new TemaRequestValidator()).When(x => x.Tema is not null);
        RuleFor(x => x.Administrador).NotNull().WithMessage("Informe o administrador da empresa.");
        When(x => x.Administrador is not null, () =>
        {
            RuleFor(x => x.Administrador!.Nome).Must(RegrasTenancy.NomeValido).WithMessage(RegrasRequest.MensagemNome);
            RuleFor(x => x.Administrador!.Email).Must(EmailHelper.Valido).WithMessage("Informe um e-mail válido.");
        });
    }
}

public sealed class AtualizarEmpresaRequestValidator : AbstractValidator<AtualizarEmpresaRequest>
{
    public AtualizarEmpresaRequestValidator()
    {
        RuleFor(x => x.Nome).Must(RegrasTenancy.NomeValido).WithMessage(RegrasRequest.MensagemNome);
        RuleFor(x => x.Dominio).Must(RegrasRequest.DominioAceito).WithMessage(RegrasRequest.MensagemDominio);
        RuleFor(x => x.EmailRemetente)
            .Must(e => e is null || EmailHelper.Valido(e)).WithMessage("Informe um e-mail válido.");
        RuleFor(x => x.Tema!).SetValidator(new TemaRequestValidator()).When(x => x.Tema is not null);
    }
}

public sealed class CriarClienteRequestValidator : AbstractValidator<CriarClienteRequest>
{
    public CriarClienteRequestValidator()
    {
        RuleFor(x => x.Nome).Must(RegrasTenancy.NomeValido).WithMessage(RegrasRequest.MensagemNome);
        RuleFor(x => x.Slug).Must(RegrasTenancy.SlugValido).WithMessage(RegrasRequest.MensagemSlug);
        RuleFor(x => x.Dominio).Must(RegrasRequest.DominioAceito).WithMessage(RegrasRequest.MensagemDominio);
        RuleFor(x => x.Tema!).SetValidator(new TemaRequestValidator()).When(x => x.Tema is not null);
    }
}

public sealed class AtualizarClienteRequestValidator : AbstractValidator<AtualizarClienteRequest>
{
    public AtualizarClienteRequestValidator()
    {
        RuleFor(x => x.Nome).Must(RegrasTenancy.NomeValido).WithMessage(RegrasRequest.MensagemNome);
        RuleFor(x => x.Dominio).Must(RegrasRequest.DominioAceito).WithMessage(RegrasRequest.MensagemDominio);
        RuleFor(x => x.Tema!).SetValidator(new TemaRequestValidator()).When(x => x.Tema is not null);
    }
}

public sealed class SalvarUnidadeRequestValidator : AbstractValidator<SalvarUnidadeRequest>
{
    public SalvarUnidadeRequestValidator()
    {
        RuleFor(x => x.Nome).Must(RegrasTenancy.NomeValido).WithMessage(RegrasRequest.MensagemNome);
        RuleFor(x => x.CodigoInep)
            .Must(i => TextoHelper.Opcional(i) is not { } texto || RegrasTenancy.InepValido(texto))
            .WithMessage("O código INEP deve ter 8 dígitos.");
        RuleFor(x => x.Distrito)
            .MaximumLength(RegrasTenancy.DistritoMaximo).WithMessage("O distrito deve ter no máximo 100 caracteres.");
    }
}

public sealed class FiltroEmpresasRequestValidator() : ValidadorDeListagem<FiltroEmpresasRequest>("nome", "criadoEm");

public sealed class FiltroClientesRequestValidator() : ValidadorDeListagem<FiltroClientesRequest>("nome", "criadoEm");

public sealed class FiltroUnidadesRequestValidator() : ValidadorDeListagem<FiltroUnidadesRequest>("nome", "distrito", "criadoEm");
