using FluentValidation;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Compartilhado.Validacao;

namespace SistemaCorrecao.Avaliacoes.Application.Validators;

public sealed class FiltroSimuladosRequestValidator()
    : ValidadorDeListagem<FiltroSimuladosRequest>("nome", "periodoInicio", "criadoEm");

public sealed class FiltroHistoricoRequestValidator() : ValidadorDeListagem<FiltroHistoricoRequest>("em");

public sealed class SalvarSimuladoRequestValidator : AbstractValidator<SalvarSimuladoRequest>
{
    public const int TurmasMaximas = 500;

    public SalvarSimuladoRequestValidator()
    {
        RuleFor(x => x.Nome)
            .Must(nome => nome?.Trim().Length is >= Simulado.NomeMinimo and <= Simulado.NomeMaximo)
            .WithMessage($"Informe de {Simulado.NomeMinimo} a {Simulado.NomeMaximo} caracteres.");
        RuleFor(x => x.AnoLetivo)
            .Must(ano => ano is >= Simulado.AnoMinimo and <= Simulado.AnoMaximo)
            .WithMessage($"Informe um ano entre {Simulado.AnoMinimo} e {Simulado.AnoMaximo}.");
        RuleFor(x => x.PeriodoInicio).NotNull().WithMessage("Informe o início do período.");
        RuleFor(x => x.PeriodoFim)
            .NotNull().WithMessage("Informe o fim do período.")
            .Must((request, fim) => fim is null || request.PeriodoInicio is null || fim >= request.PeriodoInicio)
            .WithMessage("O fim deve ser igual ou posterior ao início.");
        RuleFor(x => x.TurmaIds)
            .Must(ids => ids is { Count: > 0 and <= TurmasMaximas })
            .WithMessage("Selecione ao menos uma turma.");
    }
}

public sealed class TransicaoRequestValidator : AbstractValidator<TransicaoRequest>
{
    public TransicaoRequestValidator()
        => RuleFor(x => x.Para).NotNull().WithMessage("Informe a situação de destino.");
}

public sealed class SalvarProvaRequestValidator : AbstractValidator<SalvarProvaRequest>
{
    public SalvarProvaRequestValidator()
    {
        RuleFor(x => x.TemplateId).NotNull().WithMessage("Escolha o template do cartão.");
        RuleFor(x => x.QtdAlternativas)
            .Must(q => q is >= RegrasGabarito.AlternativasMinimas and <= RegrasGabarito.AlternativasMaximas)
            .WithMessage(
                $"A prova tem de {RegrasGabarito.AlternativasMinimas} a {RegrasGabarito.AlternativasMaximas} respostas.");
        RuleFor(x => x.QtdQuestoes)
            .Must(q => q is >= 1 and <= RegrasGabarito.QuestoesMaximas)
            .WithMessage($"A prova tem de 1 a {RegrasGabarito.QuestoesMaximas} questões.");
        RuleFor(x => x.Questoes)
            .NotNull().WithMessage("Informe o gabarito.")
            .Must((request, questoes) => questoes is null || questoes.Count == request.QtdQuestoes)
            .WithMessage("A quantidade de linhas difere da quantidade de questões.");
        RuleFor(x => x).Custom(Linhas);
    }

    /// <summary>Erros por linha: <c>questoes[i].campo</c>, com <c>i</c> = índice do array a partir de 0.</summary>
    private static void Linhas(SalvarProvaRequest request, ValidationContext<SalvarProvaRequest> contexto)
    {
        if (request.Questoes is not { Count: > 0 and <= RegrasGabarito.QuestoesMaximas } questoes)
        {
            return;
        }

        var alternativas = request.QtdAlternativas ?? RegrasGabarito.AlternativasMaximas;
        var comPeso = questoes.Any(q => q?.Peso is not null);
        HashSet<int> numeros = [];
        for (var i = 0; i < questoes.Count; i++)
        {
            var q = questoes[i];
            void Erro(string campo, string mensagem) => contexto.AddFailure($"Questoes[{i}].{campo}", mensagem);

            if (q is null)
            {
                Erro("Numero", "Linha vazia.");
                continue;
            }

            if (q.Numero is not { } numero || numero < 1 || numero > questoes.Count || !numeros.Add(numero))
            {
                Erro("Numero", "A numeração vai de 1 até a quantidade de questões, sem lacunas nem repetição.");
            }

            if (q.Gabarito is not null && RegrasGabarito.Letra(q.Gabarito, alternativas) is null)
            {
                Erro("Gabarito", $"\"{q.Gabarito}\" é inválida: a prova tem {alternativas} respostas.");
            }

            if (q.Disciplina?.Trim().Length is not (>= 1 and <= RegrasGabarito.DisciplinaMaxima))
            {
                Erro("Disciplina", $"Informe de 1 a {RegrasGabarito.DisciplinaMaxima} caracteres.");
            }

            if (q.Assunto?.Trim().Length > RegrasGabarito.AssuntoMaximo)
            {
                Erro("Assunto", $"No máximo {RegrasGabarito.AssuntoMaximo} caracteres.");
            }

            if (q.Peso is { } peso && !RegrasGabarito.PesoValido(peso))
            {
                Erro("Peso", "O peso vai de 0 a 100, com até três casas.");
            }
            else if (q.Peso is null && comPeso)
            {
                Erro("Peso", "Todas as questões precisam de peso, ou nenhuma.");
            }
        }
    }
}

public sealed class AtualizarQuestaoRequestValidator : AbstractValidator<AtualizarQuestaoRequest>
{
    public AtualizarQuestaoRequestValidator()
    {
        RuleFor(x => x.Disciplina)
            .Must(d => d?.Trim().Length is >= 1 and <= RegrasGabarito.DisciplinaMaxima)
            .When(x => x.DisciplinaInformada)
            .WithMessage($"Informe de 1 a {RegrasGabarito.DisciplinaMaxima} caracteres.");
        RuleFor(x => x.Assunto)
            .Must(a => a is null || a.Trim().Length <= RegrasGabarito.AssuntoMaximo)
            .WithMessage($"No máximo {RegrasGabarito.AssuntoMaximo} caracteres.");
        RuleFor(x => x.Peso)
            .Must(p => p is null || RegrasGabarito.PesoValido(p.Value))
            .WithMessage("O peso vai de 0 a 100, com até três casas.");
        RuleFor(x => x.Motivo)
            .Must(m => m is null || m.Trim().Length is >= ProvaQuestaoHistorico.MotivoMinimo and <= ProvaQuestaoHistorico.MotivoMaximo)
            .WithMessage(
                $"O motivo tem de {ProvaQuestaoHistorico.MotivoMinimo} a {ProvaQuestaoHistorico.MotivoMaximo} caracteres.");
    }
}

public sealed class GerarDocumentosRequestValidator : AbstractValidator<GerarDocumentosRequest>
{
    public GerarDocumentosRequestValidator()
        => RuleFor(x => x.Tipo)
            .Must(tipo => tipo is nameof(TipoDocumento.Cartoes) or nameof(TipoDocumento.ListaPresenca))
            .WithMessage("O tipo é Cartoes ou ListaPresenca.");
}
