using NSubstitute;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Cadastros;

public class TurmaEAlunoServiceTestes
{
    private readonly CenarioDeCadastros _c = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SalvarTurmaRequest Turma(Guid? unidade = null, bool? ativo = null)
        => new(unidade ?? _c.Unidade.PublicId, 2027, "5º ano", "B", Turno.Matutino, ativo);

    private SalvarAlunoRequest Aluno(
        string matricula = "2027000001", Guid? turma = null, bool? ativo = null, SituacaoAluno? situacao = null)
        => new(matricula, "Ana Exemplo", null, turma ?? _c.Turma.PublicId, situacao, ativo);

    private async Task<ErroAplicacaoException> ErroDe(Func<Task> acao)
        => await Assert.ThrowsAsync<ErroAplicacaoException>(acao);

    [Fact]
    public async Task CriarTurma_EmUnidadeForaDoEscopo_DeveResponderNaoEncontrado()
    {
        _c.Autenticar(unidade: 2);

        var erro = await ErroDe(() => _c.TurmaService.CriarAsync(Turma(), Ct));

        Assert.Equal(404, erro.Status);
        _c.Turmas.DidNotReceive().Adicionar(Arg.Any<Turma>());
    }

    [Fact]
    public async Task CriarTurma_EmUnidadeInativaOuInexistente_DeveFalharNoCampoUnidadeId()
    {
        var inativa = _c.NovaUnidade(3, "Desativada", null, ativa: false);

        foreach (var id in new[] { inativa.PublicId, Guid.NewGuid() })
        {
            var erro = await ErroDe(() => _c.TurmaService.CriarAsync(Turma(id), Ct));
            Assert.Contains("unidadeId", erro.Errors!.Keys);
        }
    }

    [Fact]
    public async Task CriarTurma_Repetida_DeveResponderDuplicadoSemGastarCodigo()
    {
        _c.Turmas.ExisteAsync(default, default, default!, default!, default, default, default).ReturnsForAnyArgs(true);

        var erro = await ErroDe(() => _c.TurmaService.CriarAsync(Turma(), Ct));

        Assert.Equal((409, "duplicado"), (erro.Status, erro.Codigo));
        _c.Turmas.DidNotReceive().Adicionar(Arg.Any<Turma>());
    }

    [Fact]
    public async Task AtualizarTurma_TrocandoDeUnidade_DeveFalharNoCampoUnidadeId()
    {
        var outra = _c.NovaUnidade(2, "E.M. Rio Negro", null);

        var erro = await ErroDe(() => _c.TurmaService.AtualizarAsync(_c.Turma.PublicId, Turma(outra.PublicId), Ct));

        Assert.Contains("unidadeId", erro.Errors!.Keys);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DesativarTurma_ComAlunoAtivo_DeveResponderTurmaComAlunos(bool porPut)
    {
        _c.Turmas.TemAlunoAtivoAsync(_c.Turma.Id, Arg.Any<CancellationToken>()).Returns(true);

        var erro = await ErroDe(() => porPut
            ? _c.TurmaService.AtualizarAsync(_c.Turma.PublicId, Turma(ativo: false), Ct)
            : _c.TurmaService.DesativarAsync(_c.Turma.PublicId, Ct));

        Assert.Equal((409, "turma-com-alunos"), (erro.Status, erro.Codigo));
        await _c.Trabalho.DidNotReceive().SalvarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DesativarTurma_SemAlunos_DeveDesativarEAuditar()
    {
        await _c.TurmaService.DesativarAsync(_c.Turma.PublicId, Ct);

        Assert.False(_c.Turma.Ativo);
        await _c.Auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Tipo == TiposAuditoria.Desativacao && e.ClienteId == CenarioDeCadastros.Tenant),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CriarAluno_EmTurmaForaDoEscopo_DeveFalharNoCampoTurmaId()
    {
        _c.Autenticar(unidade: 2);

        var erro = await ErroDe(() => _c.AlunoService.CriarAsync(Aluno(), Ct));

        Assert.Contains("turmaId", erro.Errors!.Keys);
    }

    [Fact]
    public async Task CriarAluno_EmTurmaInativa_DeveFalharNoCampoTurmaId()
    {
        _c.Turma.Desativar(temAlunoAtivo: false);

        var erro = await ErroDe(() => _c.AlunoService.CriarAsync(Aluno(), Ct));

        Assert.Contains("turmaId", erro.Errors!.Keys);
    }

    [Fact]
    public async Task CriarAluno_ComMatriculaEmUso_DeveResponderDuplicado()
    {
        _c.Alunos.ExisteMatriculaAsync("2027000001", null, Arg.Any<CancellationToken>()).Returns(true);

        var erro = await ErroDe(() => _c.AlunoService.CriarAsync(Aluno(), Ct));

        Assert.Equal("duplicado", erro.Codigo);
    }

    [Fact]
    public async Task AtualizarAluno_TrocandoAMatricula_DeveAuditarSemDadoPessoal()
    {
        var aluno = _c.NovoAluno(5, "2019000001");

        await _c.AlunoService.AtualizarAsync(aluno.PublicId, Aluno("2019000002"), Ct);

        Assert.Equal("2019000002", aluno.Matricula);
        await _c.Auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Tipo == TiposAuditoria.TrocaDeMatricula
                && !e.Detalhe!.Contains("2019") && !e.Detalhe.Contains("Ana")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AtualizarAluno_SemMudarAMatricula_NaoDeveAuditarTroca()
    {
        var aluno = _c.NovoAluno(5, "2027000001");

        await _c.AlunoService.AtualizarAsync(aluno.PublicId, Aluno(), Ct);

        await _c.Auditoria.DidNotReceive().RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Tipo == TiposAuditoria.TrocaDeMatricula), Arg.Any<CancellationToken>());
        Assert.Equal(SituacaoAluno.Ativo, aluno.Situacao);
    }

    [Fact]
    public async Task AtualizarAluno_AtivoEmTurmaInativa_DeveRecusarMasInativoPodeFicar()
    {
        var aluno = _c.NovoAluno(5, "2027000001");
        aluno.Desativar();
        _c.Turma.Desativar(temAlunoAtivo: false);

        await _c.AlunoService.AtualizarAsync(aluno.PublicId, Aluno(), Ct);
        var erro = await ErroDe(() => _c.AlunoService.AtualizarAsync(aluno.PublicId, Aluno(ativo: true), Ct));

        Assert.Contains("turmaId", erro.Errors!.Keys);
    }
}
