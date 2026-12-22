using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Application.Factories;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Leitura.Application.Jobs;

/// <summary>
/// Separa as páginas dos arquivos ainda não separados e enfileira a leitura de cada cartão em
/// <c>Recebido</c>. Repetir é seguro: a página que já virou cartão é pulada.
/// </summary>
public sealed class ProcessarLoteJob(
    ILoteRepositorio lotes,
    ICartaoRepositorio cartoes,
    IClienteAtual clienteAtual,
    IImagensDeCartao imagens,
    IArmazenamentoArquivos arquivos,
    ISequenciaTenant sequencias,
    IFilaJobs fila,
    ICorrecao correcao,
    IProcessamentoDeCartao processamento,
    IUnidadeDeTrabalho unidadeDeTrabalho) : IJobComFalha<ParametrosProcessarLote>
{
    public const string SequenciaDeCartoes = "cartao";

    private const string ArquivoIlegivel = "Não foi possível abrir o PDF.";

    public async Task ExecutarAsync(ParametrosProcessarLote parametros, IContextoJob contexto, CancellationToken ct)
    {
        if (await lotes.ObterAsync(parametros.LoteId, null, null, ct) is not { } lote)
        {
            return;
        }

        await SepararAsync(lote, ct);
        var todos = await cartoes.DoLoteAsync(lote.Id, ct);
        if (todos.Count == 0)
        {
            lote.Falhar();
            await unidadeDeTrabalho.SalvarAsync(ct);
            throw new FalhaPermanenteException("Nenhum arquivo legível no lote.");
        }

        lote.IniciarLeitura();
        await unidadeDeTrabalho.SalvarAsync(ct);

        var aLer = todos.Where(c => c.Estado == EstadoCartao.Recebido).Select(ParametrosLerCartao.De).ToList();
        await contexto.DefinirTotalAsync(aLer.Count, ct);
        if (aLer.Count == 0)
        {
            return;
        }

        contexto.AguardarFilhos();
        foreach (var leitura in aLer)
        {
            await fila.EnfileirarAsync(
                new NovoJob<ParametrosLerCartao>(TipoJob.LerCartao, ReferenciasDeJob.Cartao, leitura.CartaoId, leitura)
                {
                    PaiId = contexto.JobId,
                    ReaproveitarNaFila = true,
                },
                ct);
        }
    }

    public async Task AoFalharAsync(ParametrosProcessarLote parametros, IContextoJob contexto, CancellationToken ct)
    {
        if (await lotes.ObterAsync(parametros.LoteId, null, null, ct) is not { } lote)
        {
            return;
        }

        var todos = await cartoes.DoLoteAsync(lote.Id, ct);
        var semLeitura = new List<Cartao>();
        if (todos.Count == 0)
        {
            lote.Falhar();
        }
        else
        {
            // O que ficou sem leitura agendada vira erro, para poder ser reprocessado.
            foreach (var cartao in todos.Where(c => c.Estado == EstadoCartao.Recebido).ToList())
            {
                if (!await processamento.ManterSeForaDeAplicacaoAsync(cartao, ct))
                {
                    cartao.Falhar("A leitura do lote não foi agendada.");
                    semLeitura.Add(cartao);
                }
            }

            foreach (var arquivo in await lotes.ArquivosAsync(lote.Id, ct))
            {
                if (arquivo.Aceito)
                {
                    RecusarFaltantes(arquivo, [.. todos.Where(c => c.LoteArquivoId == arquivo.Id).Select(c => c.Pagina)]);
                }
            }

            lote.IniciarLeitura();
        }

        await unidadeDeTrabalho.SalvarAsync(ct);

        foreach (var cartao in semLeitura)
        {
            if (cartao is { SimuladoId: { } simulado, AlunoValidoId: { } aluno })
            {
                await correcao.SolicitarAsync(simulado, aluno, ct);
            }
        }
    }

    private async Task SepararAsync(Lote lote, CancellationToken ct)
    {
        var doLote = await lotes.ArquivosAsync(lote.Id, ct);
        var separadas = (await cartoes.DoLoteAsync(lote.Id, ct))
            .GroupBy(c => c.LoteArquivoId)
            .ToDictionary(g => g.Key, g => g.Select(c => c.Pagina).ToHashSet());
        var pendentes = doLote
            .Where(a => a.Aceito && (separadas.GetValueOrDefault(a.Id)?.Count ?? 0) < a.Paginas)
            .ToList();
        if (pendentes.Count == 0)
        {
            return;
        }

        lote.Dividir();
        await unidadeDeTrabalho.SalvarAsync(ct);

        var cliente = (await clienteAtual.ObterAsync(ct)).PublicId;
        foreach (var arquivo in pendentes)
        {
            var prontas = separadas.GetValueOrDefault(arquivo.Id) ?? [];
            try
            {
                var pdf = await arquivos.LerBytesAsync(arquivo.Arquivo!, ct)
                    ?? throw new InvalidDataException("Arquivo do lote não encontrado.");
                var pagina = 0;
                foreach (var png in imagens.Paginas(pdf))
                {
                    ct.ThrowIfCancellationRequested();
                    if (!prontas.Contains(++pagina) && png is not null)
                    {
                        await CriarCartaoAsync(cliente, lote, arquivo, pagina, png, ct);
                        prontas.Add(pagina);
                    }
                }

                // Só com o arquivo percorrido: recusado antes, uma nova tentativa do job o pularia.
                RecusarFaltantes(arquivo, prontas);
                await unidadeDeTrabalho.SalvarAsync(ct);
            }
            catch (InvalidDataException)
            {
                // Um arquivo ruim não trava o lote.
                arquivo.Recusar(ArquivoIlegivel);
                await unidadeDeTrabalho.SalvarAsync(ct);
            }
        }
    }

    private static void RecusarFaltantes(LoteArquivo arquivo, HashSet<int> separadas)
    {
        var faltam = Enumerable.Range(1, arquivo.Paginas ?? 0).Where(p => !separadas.Contains(p)).ToList();
        if (faltam.Count > 0)
        {
            arquivo.Recusar(
                $"Páginas não separadas (reprocesse o lote para tentar de novo): {string.Join(", ", faltam)}.");
        }
    }

    private async Task CriarCartaoAsync(
        Guid cliente, Lote lote, LoteArquivo arquivo, int pagina, byte[] png, CancellationToken ct)
    {
        var chave = CartaoFactory.ChaveDaPagina(cliente, lote, arquivo, pagina);
        await arquivos.SalvarAsync(chave, png, ct);
        var numero = await sequencias.ProximoAsync(SequenciaDeCartoes, ct);
        cartoes.Adicionar(CartaoFactory.Create(lote, arquivo, pagina, numero, chave));
        await unidadeDeTrabalho.SalvarAsync(ct);
    }
}
