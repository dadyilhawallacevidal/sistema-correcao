using Microsoft.Extensions.Options;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Leitura.Application.Factories;
using SistemaCorrecao.Leitura.Application.Jobs;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application.Services;

public sealed class LoteService(
    ILoteRepositorio lotes,
    ICartaoRepositorio cartoes,
    IReferenciasDaLeitura referencias,
    IImagensDeCartao imagens,
    IArmazenamentoArquivos arquivos,
    ISequenciaTenant sequencias,
    IFilaJobs fila,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IConsultaAvaliacoes avaliacoes,
    IOptions<LimitesDeEnvio> opcoes,
    AcessoALeitura acesso,
    IClienteAtual clienteAtual) : ILoteService
{
    private const string CampoArquivos = "arquivos";

    private LimitesDeEnvio Limites => opcoes.Value;

    public async Task<LoteEnviado> EnviarAsync(NovoEnvio envio, CancellationToken ct)
    {
        var tenant = acesso.Tenant;
        var simuladoId = await SimuladoDoEnvioAsync(envio.SimuladoId, ct);
        var descricao = TextoHelper.Opcional(envio.Descricao);
        if (descricao?.Length > Lote.DescricaoMaxima)
        {
            throw Erro.Validacao("descricao", $"Use até {Lote.DescricaoMaxima} caracteres.");
        }

        var conferidos = await ConferirAsync(envio.Arquivos, ct);
        var paginas = conferidos.Sum(a => a.Paginas);

        var agora = DateTime.UtcNow;
        var lote = LoteFactory.Create(
            tenant,
            agora,
            await sequencias.ProximoAsync($"lote-{agora:yyyyMMdd}", ct),
            descricao,
            simuladoId,
            acesso.Usuario,
            paginas);
        lotes.Adicionar(lote);
        await unidadeDeTrabalho.SalvarAsync(ct);

        var doLote = new List<LoteArquivo>();
        try
        {
            var cliente = (await clienteAtual.ObterAsync(ct)).PublicId;
            foreach (var conferido in conferidos)
            {
                var arquivo = LoteFactory.CreateArquivo(lote, conferido.Arquivo.Nome, conferido.Arquivo.Tamanho);
                if (conferido.Motivo is { } motivo)
                {
                    arquivo.Recusar(motivo);
                }
                else
                {
                    var chave = ChaveArquivo.Do(cliente, "lotes", lote.PublicId, $"{arquivo.PublicId}.pdf");
                    var gravado = await arquivos.SalvarAsync(chave, conferido.Arquivo.Abrir(), ct);
                    arquivo.Aceitar(chave, gravado.Sha256, conferido.Paginas);
                }

                lotes.Adicionar(arquivo);
                doLote.Add(arquivo);
            }

            await unidadeDeTrabalho.SalvarAsync(ct);
        }
        catch
        {
            // Lote sem job ficaria para sempre na fila, segurando o encerramento do simulado.
            await DesistirAsync(lote, []);
            throw;
        }

        var jobId = await EnfileirarAsync(lote, [], ct);
        await acesso.AuditarAsync(
            TiposAuditoria.EnvioDeLote, $"lote={lote.PublicId}; arquivos={doLote.Count}; paginas={paginas}", ct);

        return new LoteEnviado(lote.PublicId, lote.Codigo, jobId, [.. doLote.Select(a => a.ToResponse() with { Paginas = null })]);
    }

    public async Task<ResultadoPaginado<LoteItem>> ListarAsync(FiltroDeLotesRequest filtro, CancellationToken ct)
    {
        _ = acesso.Tenant;
        var pagina = await lotes.ListarAsync(
            ConsultaHelper.Interpretar(filtro, "-criadoEm"),
            new FiltroDeLotes(
                await acesso.FiltroDeSimuladoAsync(filtro.SimuladoId, ct),
                filtro.Estado,
                filtro.De?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                filtro.Ate?.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                acesso.Unidade,
                acesso.Usuario),
            ct);

        var (contadores, estado) = await ContarAsync([.. pagina.Itens.Select(l => l.Id)], ct);
        var simulados = await NomesDeSimuladosAsync(pagina.Itens, ct);
        var usuarios = await referencias.NomesDeUsuariosAsync([.. pagina.Itens.Select(l => l.EnviadoPor).Distinct()], ct);

        return new ResultadoPaginado<LoteItem>(
            [
                .. pagina.Itens.Select(l => l.ToItem(
                    estado(l),
                    contadores(l.Id),
                    l.SimuladoId is { } s ? simulados.GetValueOrDefault(s) : null,
                    usuarios.GetValueOrDefault(l.EnviadoPor, string.Empty))),
            ],
            pagina.Total,
            filtro.Pagina,
            filtro.Tamanho);
    }

    public async Task<LoteDetalhe> ObterAsync(Guid id, CancellationToken ct)
    {
        var lote = await LoteAsync(id, ct);
        var (contadores, estado) = await ContarAsync([lote.Id], ct);
        var simulados = await NomesDeSimuladosAsync([lote], ct);
        var usuarios = await referencias.NomesDeUsuariosAsync([lote.EnviadoPor], ct);

        return lote.ToDetalhe(
            estado(lote),
            contadores(lote.Id),
            await lotes.ArquivosAsync(lote.Id, ct),
            lote.SimuladoId is { } s ? simulados.GetValueOrDefault(s) : null,
            usuarios.GetValueOrDefault(lote.EnviadoPor, string.Empty));
    }

    public async Task<LoteReprocessado> ReprocessarAsync(Guid id, ReprocessarLoteRequest request, CancellationToken ct)
    {
        var lote = await LoteAsync(id, ct);
        await acesso.ExigirSimuladoAbertoAsync(lote.SimuladoId, ct);
        var todos = await cartoes.DoLoteAsync(lote.Id, ct);
        if (lote.Fase is FaseLote.Recebido or FaseLote.Dividindo || todos.Any(c => c.AguardaLeitura))
        {
            throw Erro.EstadoInvalido("O lote ainda está em processamento.");
        }

        // Página que nunca virou cartão (ou o lote que falhou antes de ter algum): separar o arquivo de novo.
        // Ela não tem unidade: quem é restrito só a retoma no lote que ele mesmo enviou.
        var incompletos = acesso.Unidade is null || lote.EnviadoPor == acesso.Usuario
            ? (await lotes.ArquivosAsync(lote.Id, ct))
                .Where(a => a.Arquivo is not null && todos.Count(c => c.LoteArquivoId == a.Id) < a.Paginas)
                .ToList()
            : [];
        var escolhidos = todos.Count == 0
            ? []
            : await ReprocessaveisAsync(todos, request, incompletos.Count > 0, ct);
        if (todos.Count == 0 || incompletos.Count > 0)
        {
            foreach (var arquivo in incompletos)
            {
                arquivo.Reativar();
            }

            lote.Dividir();
        }

        foreach (var cartao in escolhidos)
        {
            cartao.Reprocessar();
            cartoes.Adicionar(RevisaoFactory.Create(cartao, AcaoRevisao.Reprocessar, acesso.Usuario, motivo: request.Motivo));
        }

        await unidadeDeTrabalho.SalvarAsync(ct);
        var jobId = await EnfileirarAsync(lote, escolhidos, ct);
        await acesso.AuditarAsync(
            TiposAuditoria.Reprocessamento, $"lote={lote.PublicId}; cartoes={escolhidos.Count}", ct);

        return new LoteReprocessado(jobId, escolhidos.Count);
    }

    private async Task<List<Cartao>> ReprocessaveisAsync(
        IReadOnlyList<Cartao> todos, ReprocessarLoteRequest request, bool haPaginas, CancellationToken ct)
    {
        var candidatos = todos
            .Where(c => request.Apenas!.Contains(c.Estado) && (acesso.Unidade is null || c.UnidadeId == acesso.Unidade))
            .ToList();
        var fechados = (await avaliacoes.SimuladosPorIdAsync(
                [.. candidatos.Select(c => c.SimuladoId).OfType<long>().Distinct()], ct))
            .Where(s => s.Situacao != SituacaoSimulado.EmAplicacao)
            .Select(s => (long?)s.Id)
            .ToHashSet();
        var escolhidos = candidatos.Where(c => !fechados.Contains(c.SimuladoId)).ToList();

        return escolhidos.Count > 0 || haPaginas
            ? escolhidos
            : throw Erro.EstadoInvalido("Não há cartões nesses estados para reprocessar.");
    }

    /// <summary>Só depois do commit; sem o job, desfaz o que ficou esperando por ele.</summary>
    private async Task<Guid> EnfileirarAsync(Lote lote, IReadOnlyList<Cartao> aReler, CancellationToken ct)
    {
        Guid jobId;
        try
        {
            jobId = await fila.EnfileirarAsync(
                new NovoJob<ParametrosProcessarLote>(
                    TipoJob.ProcessarLote, ReferenciasDeJob.Lote, lote.PublicId, new(lote.PublicId)),
                ct);
        }
        catch
        {
            await DesistirAsync(lote, aReler);
            throw;
        }

        lote.DefinirJob(jobId);
        await unidadeDeTrabalho.SalvarAsync(ct);
        return jobId;
    }

    /// <summary>O lote fica em <c>Falhou</c> e os cartões que iam ser relidos em <c>Erro</c>, para reprocessar.</summary>
    private async Task DesistirAsync(Lote lote, IReadOnlyList<Cartao> aReler)
    {
        foreach (var cartao in aReler)
        {
            cartao.Falhar("A releitura não foi agendada.");
        }

        lote.Falhar();
        await unidadeDeTrabalho.SalvarAsync(CancellationToken.None);
    }

    private async Task<long?> SimuladoDoEnvioAsync(Guid? id, CancellationToken ct)
    {
        if (id is not { } publico)
        {
            return null;
        }

        var simulado = await avaliacoes.SimuladoAsync(publico, ct) ?? throw Erro.NaoEncontrado();
        AcessoALeitura.ExigirEmAplicacao(simulado);
        return simulado.Id;
    }

    /// <summary>Recusa arquivo a arquivo; o envio só cai se nada servir ou se passar dos totais.</summary>
    private async Task<IReadOnlyList<Conferido>> ConferirAsync(
        IReadOnlyList<ArquivoDoEnvio> recebidos, CancellationToken ct)
    {
        if (recebidos.Count == 0)
        {
            throw Erro.Validacao(CampoArquivos, "Envie ao menos um PDF.");
        }

        if (recebidos.Count > Limites.ArquivosMaximos)
        {
            throw Erro.Validacao(CampoArquivos, $"Envie no máximo {Limites.ArquivosMaximos} arquivos por lote.");
        }

        if (recebidos.Sum(a => a.Tamanho) > Limites.TamanhoMaximoTotal)
        {
            throw Erro.ArquivoGrande($"O envio passa de {Megabytes(Limites.TamanhoMaximoTotal)} MB.");
        }

        var conferidos = new List<Conferido>();
        foreach (var arquivo in recebidos)
        {
            conferidos.Add(await ConferirAsync(arquivo, ct));
        }

        if (conferidos.Sum(a => a.Paginas) > Limites.PaginasMaximas)
        {
            throw Erro.ArquivoGrande($"O envio passa de {Limites.PaginasMaximas} páginas.");
        }

        return conferidos.Any(a => a.Motivo is null)
            ? conferidos
            : throw Erro.Validacao(
                CampoArquivos,
                string.Join(" ", conferidos.Select(a => $"{LoteNome(a.Arquivo.Nome)}: {a.Motivo}")));
    }

    private async Task<Conferido> ConferirAsync(ArquivoDoEnvio arquivo, CancellationToken ct)
    {
        Conferido Recusado(string motivo) => new(arquivo, 0, motivo);

        if (arquivo.Excedido || arquivo.Tamanho > Limites.TamanhoMaximoPorArquivo)
        {
            return Recusado($"O arquivo passa de {Megabytes(Limites.TamanhoMaximoPorArquivo)} MB.");
        }

        // O stream é do formulário, que o descarta: cada chamada volta ao começo.
        var conteudo = arquivo.Abrir();
        var cabecalho = new byte[1024];
        var lidos = await conteudo.ReadAtLeastAsync(cabecalho, cabecalho.Length, throwOnEndOfStream: false, ct);
        if (cabecalho.AsSpan(0, lidos).IndexOf("%PDF-"u8) < 0)
        {
            return Recusado("O arquivo não é um PDF.");
        }

        conteudo.Position = 0;
        if (imagens.Inspecionar(conteudo) is not { Paginas: > 0 } documento)
        {
            return Recusado("Não foi possível abrir o PDF (corrompido ou protegido por senha).");
        }

        return documento.MaiorLado > Limites.LadoMaximoDaPagina
            ? Recusado("O PDF tem página grande demais para um cartão.")
            : new Conferido(arquivo, documento.Paginas, null);
    }

    private static long Megabytes(long bytes) => bytes / (1024 * 1024);

    private static string LoteNome(string nome) => Path.GetFileName(nome.Replace('\\', '/'));

    private async Task<Lote> LoteAsync(Guid id, CancellationToken ct)
    {
        _ = acesso.Tenant;
        return await lotes.ObterAsync(id, acesso.Unidade, acesso.Usuario, ct) ?? throw Erro.NaoEncontrado();
    }

    /// <summary>
    /// Os contadores são os da unidade de quem pede; o estado é o do lote inteiro, que senão pareceria concluído
    /// com trabalho ainda em outra unidade.
    /// </summary>
    private async Task<(Func<long, IReadOnlyDictionary<EstadoCartao, int>> Contadores, Func<Lote, EstadoLote> Estado)>
        ContarAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
    {
        var doLote = await PorLoteAsync(ids, null, ct);
        var daUnidade = acesso.Unidade is { } unidade ? await PorLoteAsync(ids, unidade, ct) : doLote;

        return (daUnidade, l => RegrasDeLeitura.EstadoDoLote(l.Fase, doLote(l.Id), l.TotalPaginas));
    }

    private async Task<Func<long, IReadOnlyDictionary<EstadoCartao, int>>> PorLoteAsync(
        IReadOnlyCollection<long> ids, long? unidade, CancellationToken ct)
    {
        var contagens = (await lotes.ContarAsync(ids, unidade, ct)).ToLookup(c => c.LoteId);
        return id => contagens[id].ToDictionary(c => c.Estado, c => c.Quantidade);
    }

    private async Task<IReadOnlyDictionary<long, string>> NomesDeSimuladosAsync(
        IReadOnlyList<Lote> doLote, CancellationToken ct)
        => (await avaliacoes.SimuladosPorIdAsync([.. doLote.Select(l => l.SimuladoId).OfType<long>().Distinct()], ct))
            .ToDictionary(s => s.Id, s => s.Nome);

    private sealed record Conferido(ArquivoDoEnvio Arquivo, int Paginas, string? Motivo);
}
