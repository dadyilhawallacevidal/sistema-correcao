using FluentValidation;
using SistemaCorrecao.Compartilhado.Validacao;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Resultados.Application.Validators;

public sealed class FiltroResultadosRequestValidator : ValidadorDeListagem<FiltroResultadosRequest>
{
    public FiltroResultadosRequestValidator()
        : base("nome", "nota", "matricula")
    {
        RuleFor(x => x.Situacao).IsInEnum().WithMessage("Situação desconhecida.");
    }
}

public sealed class FiltroResumoTurmasRequestValidator : ValidadorDeListagem<FiltroResumoTurmasRequest>
{
    public FiltroResumoTurmasRequestValidator()
        : base("nome", "media")
    {
    }
}

public sealed class FiltroResumoUnidadesRequestValidator : ValidadorDeListagem<FiltroResumoUnidadesRequest>
{
    public FiltroResumoUnidadesRequestValidator()
        : base("nome", "media")
    {
    }
}
