using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Cadastros.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Cadastros;

public sealed class ConsultaCadastrosTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Entrega_turmas_e_alunos_so_do_cliente_ativo()
    {
        var admin = M.A1.Admin.Http;
        var turma = await admin.CriarTurmaAsync(M.A1.Unidade1);
        var ana = Guid.Parse(await admin.CriarAlunoAsync(turma, "Q-1", "Ângela Exemplo"));
        var bia = Guid.Parse(await admin.CriarAlunoAsync(turma, "Q-2", "Bia Exemplo"));
        await admin.Enviar("DELETE", $"/alunos/{bia}").Json(204);

        await using var escopo = await Api.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var consulta = escopo.ServiceProvider.GetRequiredService<IConsultaCadastros>();

        var daTurma = Assert.Single(await consulta.TurmasAsync([Guid.Parse(turma), Guid.NewGuid()], Ct));
        Assert.Equal(("5º ano", "B", 2027, "Escola a11"), (daTurma.Serie, daTurma.Nome, daTurma.AnoLetivo, daTurma.UnidadeNome));
        Assert.Equal(Guid.Parse(M.A1.Unidade1), daTurma.UnidadePublicId);
        Assert.Equal(daTurma, Assert.Single(await consulta.TurmasPorIdAsync([daTurma.Id], Ct)));
        Assert.Equal(daTurma, await consulta.TurmaPorCodigoAsync(daTurma.Codigo, Ct));

        var ativos = Assert.Single(await consulta.AlunosDasTurmasAsync([daTurma.Id], Ct));
        Assert.Equal(ana, ativos.PublicId);
        var inativo = await consulta.AlunoAsync(bia, Ct);
        Assert.False(inativo!.Ativo);
        Assert.Equal(2, (await consulta.AlunosPorIdAsync([ativos.Id, inativo.Id], Ct)).Count);
        Assert.Equal(ana, (await consulta.AlunoPorMatriculaAsync("q-1", Ct))!.PublicId);
        Assert.Equal(ana, Assert.Single(await consulta.BuscarAlunosAsync("angela", Ct)).PublicId);
        Assert.Empty(await consulta.BuscarAlunosAsync(" ", Ct));

        await using var deFora = await Api.Fabrica.EscopoDoClienteAsync(M.B.Admin, M.B);
        var alheia = deFora.ServiceProvider.GetRequiredService<IConsultaCadastros>();
        Assert.Empty(await alheia.TurmasPorIdAsync([daTurma.Id], Ct));
        Assert.Null(await alheia.AlunoAsync(ana, Ct));
        Assert.Null(await alheia.AlunoPorMatriculaAsync("Q-1", Ct));
    }
}
