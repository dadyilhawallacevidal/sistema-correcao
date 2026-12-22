using Microsoft.Extensions.Logging;
using NSubstitute;
using SistemaCorrecao.Cadastros.Application.Portas;
using SistemaCorrecao.Cadastros.Application.Services;
using SistemaCorrecao.Cadastros.Application.Validators;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Tenancy.Domain;
using SistemaCorrecao.Testes.Unidade.Apoio;
using IUnidadeDeTrabalho = SistemaCorrecao.Compartilhado.Persistencia.IUnidadeDeTrabalho;

namespace SistemaCorrecao.Testes.Unidade.Cadastros;

/// <summary>Cliente 10 com uma unidade ativa (1), uma turma (100) e um operador autenticado.</summary>
public sealed class CenarioDeCadastros
{
    public const long Tenant = 10;

    private readonly Cenario _base = new();

    public CenarioDeCadastros()
    {
        ClienteAtual.ObterAsync(Arg.Any<CancellationToken>()).Returns(new ClienteAtivo(Guid.NewGuid(), "cliente-a"));
        Unidade = NovaUnidade(1, "E.M. Monte Alegre", "13045600");
        Turma = Cenario.ComId(new Turma(Tenant, 1, Unidade.Id, 2027, "5º ano", "B", Turno.Matutino), 100);
        Turmas.ObterAsync(Turma.PublicId, Arg.Any<CancellationToken>()).Returns(Turma);
        Turmas.ObterDetalheAsync(Turma.PublicId, Arg.Any<CancellationToken>())
            .Returns(_ => new TurmaDetalhe(Turma, Unidade.PublicId, Unidade.Nome, 0));
        Trabalho.EmTransacaoAsync(Arg.Any<Func<Task<bool>>>(), Arg.Any<CancellationToken>())
            .Returns(c => c.ArgAt<Func<Task<bool>>>(0)());
        Autenticar();
    }

    public UnidadeEscolar Unidade { get; }

    public Turma Turma { get; }

    public ITurmaRepositorio Turmas { get; } = Substitute.For<ITurmaRepositorio>();

    public IAlunoRepositorio Alunos { get; } = Substitute.For<IAlunoRepositorio>();

    public IImportacaoRepositorio Importacoes { get; } = Substitute.For<IImportacaoRepositorio>();

    public ILeitorDePlanilha Leitor { get; } = Substitute.For<ILeitorDePlanilha>();

    public IArmazenamentoArquivos Armazenamento { get; } = Substitute.For<IArmazenamentoArquivos>();

    public IFilaJobs Fila { get; } = Substitute.For<IFilaJobs>();

    public IUnidadeRepositorio Unidades => _base.Unidades;

    public IClienteAtual ClienteAtual { get; } = Substitute.For<IClienteAtual>();

    public IRegistroAuditoria Auditoria => _base.Auditoria;

    public IUnidadeDeTrabalho Trabalho => _base.UnidadeDeTrabalho;

    public ContextoAtual Contexto => _base.Contexto;

    public TimeProvider Relogio { get; } = new RelogioFixo();

    public LogDeTeste Log { get; } = new();

    public ArquivoDaImportacao Arquivo => new(Armazenamento, ClienteAtual);

    public TurmaService TurmaService => new(
        Turmas, Unidades, _base.Sequencias, Trabalho, Auditoria, Contexto);

    public AlunoService AlunoService => new(Alunos, Turmas, Trabalho, Auditoria, Contexto);

    public VerificacaoDeImportacao Verificacao => new(Alunos, Turmas);

    public ImportacaoService ImportacaoService => new(
        Importacoes, Verificacao, Leitor, Arquivo, new MapeamentoImportacaoValidator(), Fila, Trabalho,
        Auditoria, Contexto, Relogio, Log);

    public void Autenticar(long? unidade = null)
        => Contexto.Definir(
            new UsuarioAtual(7, Guid.NewGuid(), Perfil.Operador, 1, "jti"), Tenant, unidade);

    public UnidadeEscolar NovaUnidade(long id, string nome, string? inep, bool ativa = true)
    {
        var unidade = Cenario.ComId(new UnidadeEscolar(Tenant, nome, inep, null), id);
        if (!ativa)
        {
            unidade.Desativar();
        }

        Unidades.ObterAsync(unidade.PublicId, Arg.Any<CancellationToken>()).Returns(unidade);
        return unidade;
    }

    public Aluno NovoAluno(long id, string matricula, long turma = 100, long unidade = 1)
    {
        var aluno = Cenario.ComId(
            new Aluno(Tenant, matricula, "Ana Exemplo", new DateOnly(2016, 1, 2), turma, SituacaoAluno.Transferido), id);
        Alunos.ObterAsync(aluno.PublicId, Arg.Any<CancellationToken>()).Returns(aluno);
        Alunos.ObterDetalheAsync(aluno.PublicId, Arg.Any<CancellationToken>()).Returns(
            _ => new AlunoDetalhe(aluno, Turma, Unidade.Nome));
        return aluno;
    }

    public sealed class LogDeTeste : ILogger<ImportacaoService>
    {
        public List<LogLevel> Niveis { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Niveis.Add(logLevel);
    }

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    }
}
