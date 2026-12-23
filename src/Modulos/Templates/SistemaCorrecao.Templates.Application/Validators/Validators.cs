using FluentValidation;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Validacao;
using SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Validators;

public sealed class FiltroTemplatesRequestValidator : ValidadorDeListagem<FiltroTemplatesRequest>
{
    public FiltroTemplatesRequestValidator()
        : base("codigoQr", "nome")
    {
    }
}

public sealed class SalvarTemplateRequestValidator : AbstractValidator<SalvarTemplateRequest>
{
    public SalvarTemplateRequestValidator()
    {
        RuleFor(x => x.Tipo).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Informe o tipo.")
            .IsInEnum().WithMessage("Tipo inválido.");
        RuleFor(x => x.CodigoQr)
            .Must(c => c is >= 1 and <= RegrasTemplate.CodigoQrMaximo)
            .WithMessage($"Use um número de 1 a {RegrasTemplate.CodigoQrMaximo}.");
        RuleFor(x => x.Nome)
            .Must(n => n?.Trim().Length is >= RegrasTemplate.NomeMinimo and <= RegrasTemplate.NomeMaximo)
            .WithMessage($"Informe de {RegrasTemplate.NomeMinimo} a {RegrasTemplate.NomeMaximo} caracteres.");
        RuleFor(x => x.QtdQuestoes)
            .Must(q => q is >= 1 and <= RegrasTemplate.QuestoesMaximo)
            .WithMessage($"Use um número de 1 a {RegrasTemplate.QuestoesMaximo}.");
        RuleFor(x => x.QtdAlternativas)
            .Must(q => q is >= RegrasTemplate.AlternativasMinimo and <= RegrasTemplate.AlternativasMaximo)
            .WithMessage($"Use um número de {RegrasTemplate.AlternativasMinimo} a {RegrasTemplate.AlternativasMaximo}.");
        RuleFor(x => x.VersaoTxt)
            .Must(v => v is null || RegrasTemplate.VersoesTxt.Contains(v))
            .WithMessage($"Use uma destas versões: {string.Join(", ", RegrasTemplate.VersoesTxt)}.");
        RuleFor(x => x.OrigemMaster)
            .Must(o => o is null || Enum.GetNames<OrigemDoMaster>().Contains(o))
            .WithMessage($"Use {string.Join(" ou ", Enum.GetNames<OrigemDoMaster>())}.");
        RuleFor(x => x).Custom(ValidarCartao);
    }

    /// <summary>O desenho e as quantidades dependem do tipo e da versão do txt do mesmo pedido.</summary>
    private static void ValidarCartao(SalvarTemplateRequest request, ValidationContext<SalvarTemplateRequest> contexto)
    {
        var versao = request.VersaoTxt ?? RegrasTemplate.VersaoTxtPadrao;
        if (!RegrasTemplate.VersoesTxt.Contains(versao))
        {
            return;
        }

        foreach (var (campo, mensagem) in RegrasTemplate.ValidarCartao(
                     request.Tipo, versao, request.OrigemMaster == nameof(OrigemDoMaster.Desenho),
                     request.QtdFlags, request.QtdCodigoDeficiencia))
        {
            contexto.AddFailure(campo, mensagem);
        }
    }
}

public sealed class ExtrairLayoutRequestValidator : AbstractValidator<ExtrairLayoutRequest>
{
    private const int CoordenadaMaxima = 20000;

    public ExtrairLayoutRequestValidator()
    {
        RuleFor(x => x.Motivo)
            .Must(m => m?.Trim().Length is >= RegrasTemplate.MotivoMinimo and <= RegrasTemplate.MotivoMaximo)
            .WithMessage($"Informe de {RegrasTemplate.MotivoMinimo} a {RegrasTemplate.MotivoMaximo} caracteres.");
        RuleFor(x => x.Parametros!.Qr)
            .Must(q => q is
            {
                X: >= 0 and <= CoordenadaMaxima,
                Y: >= 0 and <= CoordenadaMaxima,
                Largura: >= 1 and <= CoordenadaMaxima,
                Altura: >= 1 and <= CoordenadaMaxima,
            })
            .WithMessage("Informe x, y, largura e altura válidos.")
            .When(x => x.Parametros?.Qr is not null);
        RuleFor(x => x.Parametros!.MinimoAlternativas)
            .InclusiveBetween(0, RegrasTemplate.AlternativasMaximo)
            .WithMessage($"Use um número de 0 a {RegrasTemplate.AlternativasMaximo}.")
            .When(x => x.Parametros?.MinimoAlternativas is not null);
        RuleFor(x => x.Parametros!.MinimoLinhasPorColuna)
            .InclusiveBetween(0, RegrasTemplate.QuestoesMaximo)
            .WithMessage($"Use um número de 0 a {RegrasTemplate.QuestoesMaximo}.")
            .When(x => x.Parametros?.MinimoLinhasPorColuna is not null);
    }
}

public sealed class SalvarCalibracaoRequestValidator : AbstractValidator<SalvarCalibracaoRequest>
{
    public SalvarCalibracaoRequestValidator()
    {
        RuleFor(x => x).Custom((request, contexto) =>
        {
            foreach (var (campo, mensagem) in RegrasCalibracao.Validar(request.ToDomain()))
            {
                contexto.AddFailure(campo, mensagem);
            }
        });
    }
}

public sealed class SalvarPosicoesRequestValidator : AbstractValidator<SalvarPosicoesRequest>
{
    private const int MaximoDePosicoes = 5;

    public SalvarPosicoesRequestValidator()
    {
        RuleFor(x => x.Posicoes).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Informe as posições (lista vazia volta aos padrões).")
            .Must(p => p!.Count <= MaximoDePosicoes).WithMessage($"Informe no máximo {MaximoDePosicoes} posições.");
        RuleForEach(x => x.Posicoes)
            .Must(p => p is { Campo: { } campo, X: not null, Y: not null, Largura: not null, Altura: not null }
                && Enum.IsDefined(campo))
            .WithMessage("Informe campo, x, y, largura e altura.");
    }
}

public sealed class SalvarDesenhoRequestValidator : AbstractValidator<SalvarDesenhoRequest>
{
    public SalvarDesenhoRequestValidator()
    {
        RuleFor(x => x.Revisao).Must(r => r is >= 0).WithMessage("Informe a revisão lida (0 na primeira gravação).");
        RuleFor(x => x.Documento).Custom((documento, contexto) =>
        {
            if (documento is not { } informado)
            {
                contexto.AddFailure("documento", "Informe o documento do desenho.");
                return;
            }

            foreach (var (caminho, mensagem) in EsquemaDoDesenho.Ler(informado).Erros)
            {
                contexto.AddFailure(caminho, mensagem);
            }
        });
    }
}

public sealed class RenderizarDesenhoRequestValidator : AbstractValidator<RenderizarDesenhoRequest>
{
    public RenderizarDesenhoRequestValidator()
    {
        RuleFor(x => x.Revisao).Must(r => r is >= 0).WithMessage("Informe a revisão do desenho salvo.");
        RuleFor(x => x.Motivo)
            .Must(m => m?.Trim().Length is >= RegrasTemplate.MotivoMinimo and <= RegrasTemplate.MotivoMaximo)
            .WithMessage($"Informe de {RegrasTemplate.MotivoMinimo} a {RegrasTemplate.MotivoMaximo} caracteres.");
    }
}

public sealed class ImportarDesenhoRequestValidator : AbstractValidator<ImportarDesenhoRequest>
{
    public ImportarDesenhoRequestValidator()
        => RuleFor(x => x.Revisao).Must(r => r is >= 0).WithMessage("Informe a revisão lida (0 sem desenho).");
}

public sealed class ImportarDeArquivoRequestValidator : AbstractValidator<ImportarDeArquivoRequest>
{
    public ImportarDeArquivoRequestValidator()
    {
        RuleFor(x => x.Revisao).Must(r => r is >= 0).WithMessage("Informe a revisão lida (0 sem desenho).");
        RuleFor(x => x.VersaoLayout).Must(v => v is null or >= 1).WithMessage("Informe uma versão de layout a partir de 1.");
    }
}
