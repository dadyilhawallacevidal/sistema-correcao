using FluentValidation;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Validacao;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Identidade.Domain;

namespace SistemaCorrecao.Identidade.Application.Validators;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Informe o e-mail.")
            .MaximumLength(Usuario.EmailMaximo).WithMessage("E-mail longo demais.");
        RuleFor(x => x.Senha).NotEmpty().WithMessage("Informe a senha.")
            .MaximumLength(PoliticaSenha.Maximo).WithMessage("Senha longa demais.");
    }
}

public sealed class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator()
        => RuleFor(x => x.RefreshToken).NotEmpty().WithMessage("Informe o refresh token.");
}

public sealed class TrocarClienteRequestValidator : AbstractValidator<TrocarClienteRequest>
{
    public TrocarClienteRequestValidator()
        => RuleFor(x => x.ClienteId).NotEmpty().WithMessage("Informe o cliente.");
}

public sealed class TrocarSenhaRequestValidator : AbstractValidator<TrocarSenhaRequest>
{
    public TrocarSenhaRequestValidator()
    {
        RuleFor(x => x.SenhaAtual).NotEmpty().WithMessage("Informe a senha atual.")
            .MaximumLength(PoliticaSenha.Maximo).WithMessage("Senha longa demais.");
        RuleFor(x => x.NovaSenha).NotEmpty().WithMessage("Informe a nova senha.");
    }
}

public sealed class CriarUsuarioRequestValidator : AbstractValidator<CriarUsuarioRequest>
{
    public CriarUsuarioRequestValidator()
    {
        RuleFor(x => x.Nome).Must(RegrasUsuarioRequest.NomeValido).WithMessage(RegrasUsuarioRequest.MensagemNome);
        RuleFor(x => x.Email).Must(EmailHelper.Valido).WithMessage(RegrasUsuarioRequest.MensagemEmail);
        RuleFor(x => x.Perfil).Must(p => RegrasPerfil.TentarConverter(p, out _)).WithMessage(RegrasUsuarioRequest.MensagemPerfil);
        RuleForEach(x => x.Vinculos).ChildRules(vinculo =>
            vinculo.RuleFor(v => v.ClienteId).NotEmpty().WithMessage("Informe o cliente do vínculo."));
    }
}

public sealed class AtualizarUsuarioRequestValidator : AbstractValidator<AtualizarUsuarioRequest>
{
    public AtualizarUsuarioRequestValidator()
    {
        RuleFor(x => x.Nome).Must(RegrasUsuarioRequest.NomeValido).WithMessage(RegrasUsuarioRequest.MensagemNome);
        RuleFor(x => x.Email).Must(EmailHelper.Valido).WithMessage(RegrasUsuarioRequest.MensagemEmail);
        RuleFor(x => x.Perfil).Must(p => RegrasPerfil.TentarConverter(p, out _)).WithMessage(RegrasUsuarioRequest.MensagemPerfil);
    }
}

public sealed class FiltroUsuariosRequestValidator : ValidadorDeListagem<FiltroUsuariosRequest>
{
    public FiltroUsuariosRequestValidator()
        : base("nome", "email", "ultimoAcessoEm", "criadoEm")
    {
        RuleFor(x => x.Perfil)
            .Must(p => p is null || RegrasPerfil.TentarConverter(p, out _))
            .WithMessage(RegrasUsuarioRequest.MensagemPerfil);
    }
}

internal static class RegrasUsuarioRequest
{
    public const string MensagemNome = "O nome deve ter entre 3 e 150 caracteres.";
    public const string MensagemEmail = "Informe um e-mail válido.";
    public const string MensagemPerfil = "Perfil inválido.";

    public static bool NomeValido(string? nome) => nome?.Trim().Length is >= Usuario.NomeMinimo and <= Usuario.NomeMaximo;
}
