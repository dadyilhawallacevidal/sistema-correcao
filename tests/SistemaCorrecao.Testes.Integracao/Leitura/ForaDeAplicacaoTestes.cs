using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Application.Jobs;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class ForaDeAplicacaoTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Releitura_depois_de_encerrado_deixa_o_cartao_identificado_como_estava()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (_, cartoes) = await cenario.LoteLidoAsync(
            new Pagina(Cenario.Qr(Cenario.Ana)), new Pagina(Cenario.Qr(Cenario.Ana)));
        cenario.Portas.Correcoes.Clear();
        // Qual das duas páginas iguais vale depende de qual foi lida primeiro.
        if ((await cenario.CartaoAsync(cartoes[0])).Texto("estado") == "Duplicado")
        {
            cartoes = [cartoes[1], cartoes[0]];
        }

        // O job já estava na fila quando o simulado saiu de aplicação.
        await using var escopo = await cenario.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var ids = cartoes.Select(Guid.Parse).ToList();
        foreach (var cartao in await db.Set<Cartao>().Where(c => ids.Contains(c.PublicId)).ToListAsync(Ct))
        {
            cartao.Reprocessar();
        }

        await db.SaveChangesAsync(Ct);
        var leituras = await db.Set<LeituraOmr>().CountAsync(Ct);
        cenario.Portas.Simulados[0] = cenario.Portas.Simulados[0] with { Situacao = SituacaoSimulado.Encerrado };
        var fila = escopo.ServiceProvider.GetRequiredService<IFilaJobs>();
        foreach (var id in ids)
        {
            var job = await fila.EnfileirarAsync(
                new NovoJob<ParametrosLerCartao>(TipoJob.LerCartao, ReferenciasDeJob.Cartao, id, new(id)), Ct);
            await cenario.AguardarJobAsync(job.ToString());
        }

        var valido = await cenario.CartaoAsync(cartoes[0]);
        var repetido = await cenario.CartaoAsync(cartoes[1]);
        Assert.Equal(("Lido", "Duplicado"), (valido.Texto("estado"), repetido.Texto("estado")));
        Assert.Equal(Cenario.Ana, valido.Texto("aluno.matricula"));
        Assert.Equal("simuladoForaDeAplicacao", valido.Texto("alerta.motivo"));
        Assert.Equal("cartaoJaRecebido", repetido.Texto("alerta.motivo"));
        var gravados = await db.Set<Cartao>().AsNoTracking().Where(c => ids.Contains(c.PublicId))
            .ToDictionaryAsync(c => c.PublicId.ToString(), c => c.AlunoValidoId, Ct);
        Assert.Equal([cenario.Portas.Alunos[0].Id, null], cartoes.Select(c => gravados[c]));
        Assert.Equal(leituras, await db.Set<LeituraOmr>().CountAsync(Ct));
        Assert.Empty(cenario.Portas.Correcoes);
    }
}
