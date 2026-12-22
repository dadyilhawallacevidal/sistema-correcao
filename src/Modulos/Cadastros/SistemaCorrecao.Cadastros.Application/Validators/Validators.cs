using FluentValidation;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Validacao;

namespace SistemaCorrecao.Cadastros.Application.Validators;

public sealed class SalvarTurmaRequestValidator : AbstractValidator<SalvarTurmaRequest>
{
    public SalvarTurmaRequestValidator()
    {
        RuleFor(x => x.UnidadeId).NotNull().WithMessage("Informe a unidade.");
        RuleFor(x => x.AnoLetivo).Must(RegrasCadastros.AnoLetivoValido).WithMessage(RegrasCadastros.MensagemAnoLetivo);
        RuleFor(x => x.Serie).Must(RegrasCadastros.SerieValida).WithMessage(RegrasCadastros.MensagemSerie);
        RuleFor(x => x.Nome).Must(RegrasCadastros.NomeDaTurmaValido).WithMessage(RegrasCadastros.MensagemNomeDaTurma);
        RuleFor(x => x.Turno)
            .NotNull().WithMessage("Informe o turno.")
            .IsInEnum().WithMessage("Turno inválido.");
    }
}

public sealed class SalvarAlunoRequestValidator : AbstractValidator<SalvarAlunoRequest>
{
    public SalvarAlunoRequestValidator(TimeProvider relogio)
    {
        RuleFor(x => x.Matricula).Must(RegrasCadastros.MatriculaValida).WithMessage(RegrasCadastros.MensagemMatricula);
        RuleFor(x => x.Nome).Must(RegrasCadastros.NomeDeAlunoValido).WithMessage(RegrasCadastros.MensagemNomeDeAluno);
        RuleFor(x => x.DataNascimento)
            .Must(data => data is null || RegrasCadastros.DataNascimentoValida(
                data.Value, DateOnly.FromDateTime(relogio.GetUtcNow().UtcDateTime)))
            .WithMessage(RegrasCadastros.MensagemDataNascimento);
        RuleFor(x => x.TurmaId).NotNull().WithMessage("Informe a turma.");
        RuleFor(x => x.Situacao).IsInEnum().WithMessage("Situação inválida.");
    }
}

public sealed class FiltroTurmasRequestValidator : ValidadorDeListagem<FiltroTurmasRequest>
{
    public FiltroTurmasRequestValidator()
        : base("nome", "serie", "anoLetivo")
        => RuleFor(x => x.Turno).IsInEnum().WithMessage("Turno inválido.");
}

public sealed class FiltroAlunosRequestValidator : ValidadorDeListagem<FiltroAlunosRequest>
{
    public FiltroAlunosRequestValidator()
        : base("nome", "matricula", "criadoEm")
        => RuleFor(x => x.Situacao).IsInEnum().WithMessage("Situação inválida.");
}

public sealed class FiltroLinhasRequestValidator : ValidadorDeListagem<FiltroLinhasRequest>
{
    public FiltroLinhasRequestValidator()
        : base("linha")
        => RuleFor(x => x.Resultado).IsInEnum().WithMessage("Resultado inválido.");
}

/// <summary>O mapeamento recebido junto com os títulos da planilha.</summary>
public sealed record MapeamentoRecebido(
    IReadOnlyDictionary<string, string?> Mapeamento,
    IReadOnlySet<string> Colunas);

/// <summary>
/// Chamado pelo serviço, e não pelo filtro global: o contrato quer a chave <c>mapeamento.&lt;Campo&gt;</c>
/// com o nome do campo como veio, e o filtro a passaria para camelCase.
/// </summary>
public sealed class MapeamentoImportacaoValidator : AbstractValidator<MapeamentoRecebido>
{
    private static readonly CampoImportacao[] Obrigatorios =
    [
        CampoImportacao.Matricula, CampoImportacao.Nome, CampoImportacao.Unidade, CampoImportacao.Turma,
        CampoImportacao.Serie, CampoImportacao.Turno,
    ];

    public MapeamentoImportacaoValidator()
        => RuleFor(x => x).Custom((recebido, contexto) =>
        {
            var informados = new HashSet<CampoImportacao>();
            foreach (var (nome, coluna) in recebido.Mapeamento)
            {
                if (Campo(nome) is not { } campo || (coluna is not null && !informados.Add(campo)))
                {
                    contexto.AddFailure($"mapeamento.{nome}", "Campo desconhecido ou repetido.");
                }
                else if (coluna is not null && !recebido.Colunas.Contains(coluna))
                {
                    contexto.AddFailure($"mapeamento.{campo}", "A planilha não tem essa coluna.");
                }
            }

            foreach (var campo in Obrigatorios.Where(c => !informados.Contains(c)))
            {
                contexto.AddFailure($"mapeamento.{campo}", "Escolha a coluna.");
            }
        });

    /// <summary>Só pelo nome: número não vira campo.</summary>
    public static CampoImportacao? Campo(string nome)
        => Enum.GetValues<CampoImportacao>()
            .Cast<CampoImportacao?>()
            .FirstOrDefault(c => string.Equals(c.ToString(), nome, StringComparison.OrdinalIgnoreCase));
}
