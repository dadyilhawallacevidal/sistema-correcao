using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Leitura.Application.Jobs;

/// <summary>Lê um cartão. Repetir é seguro: cartão que já saiu da fila não é lido de novo.</summary>
public sealed class LerCartaoJob(
    ICartaoRepositorio cartoes,
    IProcessamentoDeCartao processamento,
    ICorrecao correcao,
    IUnidadeDeTrabalho unidadeDeTrabalho) : IJobComFalha<ParametrosLerCartao>
{
    private const string Falha = "Não foi possível ler o cartão.";

    public async Task ExecutarAsync(ParametrosLerCartao parametros, IContextoJob contexto, CancellationToken ct)
    {
        if (await cartoes.ObterAsync(parametros.CartaoId, null, ct) is not { } cartao)
        {
            return;
        }

        if (!cartao.AguardaLeitura && cartao.Estado != EstadoCartao.Erro)
        {
            // Tentativa anterior gravou a leitura e caiu antes de pedir a correção.
            if (contexto.Tentativa > 1)
            {
                await RepetirCorrecaoAsync(cartao, parametros, ct);
            }

            return;
        }

        cartao.IniciarLeitura();
        try
        {
            await unidadeDeTrabalho.SalvarAsync(ct);
        }
        catch (ErroAplicacaoException erro) when (erro.Status == 409)
        {
            // Outra pessoa mexeu no cartão enquanto o job começava: a ação dela vale.
            return;
        }

        await processamento.ProcessarAsync(cartao, ct);
    }

    private async Task RepetirCorrecaoAsync(Cartao cartao, ParametrosLerCartao parametros, CancellationToken ct)
    {
        var alvos = new HashSet<(long, long)>();
        if (cartao is
            {
                Estado: EstadoCartao.Lido or EstadoCartao.Revisado or EstadoCartao.RequerRevisao or EstadoCartao.Duplicado,
                SimuladoId: { } simulado,
                AlunoId: { } aluno,
            })
        {
            alvos.Add((simulado, aluno));
        }

        // Quem perdeu o cartão nesta leitura já não aparece nele.
        if (parametros is { SimuladoAnterior: { } antes, AlunoAnterior: { } anterior })
        {
            alvos.Add((antes, anterior));
        }

        foreach (var (simuladoId, alunoId) in alvos)
        {
            await correcao.SolicitarAsync(simuladoId, alunoId, ct);
        }
    }

    public async Task AoFalharAsync(ParametrosLerCartao parametros, IContextoJob contexto, CancellationToken ct)
    {
        if (await cartoes.ObterAsync(parametros.CartaoId, null, ct) is { AguardaLeitura: true } cartao
            && !await processamento.ManterSeForaDeAplicacaoAsync(cartao, ct))
        {
            cartao.Falhar(Falha);
            await unidadeDeTrabalho.SalvarAsync(ct);

            // Releitura que falhou: a nota calculada com a leitura anterior deixa de valer.
            if (cartao is { SimuladoId: { } simulado, AlunoValidoId: { } aluno })
            {
                await correcao.SolicitarAsync(simulado, aluno, ct);
            }
        }
    }
}
