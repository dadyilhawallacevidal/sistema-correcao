using System.Globalization;
using Microsoft.Extensions.Logging;
using SistemaCorrecao.Cadastros.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Cadastros.Application.Factories;
using SistemaCorrecao.Cadastros.Application.Helpers;
using SistemaCorrecao.Cadastros.Application.Jobs;
using SistemaCorrecao.Cadastros.Application.Portas;
using SistemaCorrecao.Cadastros.Application.Validators;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Csv;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;

namespace SistemaCorrecao.Cadastros.Application.Services;

/// <summary>
/// Importação de alunos (contrato do piloto, itens 11 a 17). Quem é restrito a uma unidade só alcança as
/// importações enviadas por ela.
/// </summary>
public sealed class ImportacaoService(
    IImportacaoRepositorio importacoes,
    VerificacaoDeImportacao verificacao,
    ILeitorDePlanilha leitor,
    ArquivoDaImportacao arquivo,
    MapeamentoImportacaoValidator validador,
    IFilaJobs fila,
    IUnidadeDeTrabalho trabalho,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto,
    TimeProvider relogio,
    ILogger<ImportacaoService> log) : IImportacaoService, ITarefaDiaria
{
    /// <summary>Tipo de referência dos jobs de importação.</summary>
    public const string Referencia = "Importacao";

    /// <summary>Quanto tempo as linhas e o arquivo ficam guardados depois do fim.</summary>
    public static readonly TimeSpan Retencao = TimeSpan.FromDays(30);

    /// <summary>Depois disso, o que ficou em <c>Enviada</c> ou <c>Validada</c> é abandonado e sai.</summary>
    public static readonly TimeSpan RetencaoDaAbandonada = TimeSpan.FromDays(7);

    private long Tenant => contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public async Task<ImportacaoEnviadaResponse> EnviarAsync(
        string nomeArquivo, Stream conteudo, string? anoLetivo, CancellationToken ct)
    {
        var tenant = Tenant;
        if (!int.TryParse(anoLetivo, NumberStyles.None, CultureInfo.InvariantCulture, out var ano)
            || !RegrasCadastros.AnoLetivoValido(ano))
        {
            throw Erro.Validacao("anoLetivo", RegrasCadastros.MensagemAnoLetivo);
        }

        var planilha = leitor.Ler(conteudo);
        await ExpurgarAsync(ct);

        var importacao = ImportacaoFactory.Create(tenant, nomeArquivo, ano, contexto.UnidadeId, planilha);
        conteudo.Position = 0;
        await arquivo.SalvarAsync(importacao.PublicId, conteudo, ct);
        IReadOnlyList<ImportacaoColuna> colunas = [];
        try
        {
            await trabalho.EmTransacaoAsync(
                async () =>
                {
                    importacoes.Adicionar(importacao);
                    await trabalho.SalvarAsync(ct);
                    colunas = ImportacaoFactory.Colunas(tenant, importacao.Id, planilha);
                    importacoes.Adicionar(colunas);
                    await trabalho.SalvarAsync(ct);
                    return true;
                },
                ct);
        }
        catch
        {
            await arquivo.ApagarAsync(importacao.PublicId, CancellationToken.None);
            throw;
        }

        return importacao.ToEnviadaResponse(colunas, SugestaoDeMapeamentoHelper.Sugerir(planilha.Colunas));
    }

    public async Task<ImportacaoResponse> ObterAsync(Guid id, CancellationToken ct)
    {
        var importacao = await ObterVisivelAsync(id, ct);
        return importacao.ToResponse(
            await importacoes.ColunasAsync(importacao.Id, ct), await importacoes.MapeamentoAsync(importacao.Id, ct));
    }

    public async Task<Guid> MapearAsync(Guid id, SalvarMapeamentoRequest request, CancellationToken ct)
    {
        var importacao = await ObterVisivelAsync(id, ct);
        importacao.Mapear(request.AtualizarExistentes ?? false);
        var mapeamento = await ValidarAsync(importacao, request, ct);

        await trabalho.EmTransacaoAsync(
            async () =>
            {
                await importacoes.ApagarMapeamentoAsync(importacao.Id, ct);
                await importacoes.ApagarLinhasAsync(importacao.Id, ct);
                importacoes.Adicionar(ImportacaoFactory.Mapeamento(importacao.TenantId, importacao.Id, mapeamento));
                await trabalho.SalvarAsync(ct);
                return true;
            },
            ct);

        return await EnfileirarAsync(
            importacao, TipoJob.ValidarImportacao, new ValidarImportacaoParametros(importacao.PublicId),
            importacao.DesfazerMapeamento, ct);
    }

    public async Task<ResultadoPaginado<LinhaImportacaoResponse>> ListarLinhasAsync(
        Guid id, FiltroLinhasRequest filtro, CancellationToken ct)
    {
        var importacao = await ObterVisivelAsync(id, ct);
        var pagina = await importacoes.ListarLinhasAsync(
            importacao.Id, ConsultaHelper.Interpretar(filtro, "linha"), filtro.Resultado, ct);

        return new ResultadoPaginado<LinhaImportacaoResponse>(
            [.. pagina.Itens.Select(l => l.ToResponse())], pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<byte[]> RelatorioAsync(Guid id, CancellationToken ct)
    {
        var importacao = await ObterVisivelAsync(id, ct);
        if (importacao.Estado is not (EstadoImportacao.Validada or EstadoImportacao.Importando
            or EstadoImportacao.Concluida))
        {
            throw Erro.EstadoInvalido("A planilha ainda não foi validada.");
        }

        if (importacao.ConteudoApagado)
        {
            throw Erro.EstadoInvalido("As linhas desta importação já foram apagadas.");
        }

        var csv = new CsvEscritor().Linha("linha", "matricula", "nome", "resultado", "acao", "mensagens");
        foreach (var linha in await importacoes.LinhasAsync(importacao.Id, ct))
        {
            csv.Linha(
                linha.Linha, linha.Matricula, linha.Nome, linha.Resultado.ToString(), linha.Acao.ToString(),
                string.Join(' ', linha.Mensagens.OrderBy(m => m.Id).Select(m => m.Texto)));
        }

        await AuditarAsync(TiposAuditoria.DownloadDeCsv, importacao, ct);
        return csv.ParaBytes();
    }

    public async Task<Guid> ConfirmarAsync(Guid id, ConfirmarImportacaoRequest request, CancellationToken ct)
    {
        var importacao = await ObterVisivelAsync(id, ct);
        importacao.Confirmar();
        var ignorarAvisos = request.IgnorarAvisos ?? false;
        var linhas = (await importacoes.LinhasAsync(importacao.Id, ct)).Where(l => l.Entra(ignorarAvisos)).ToList();
        if ((await verificacao.VerificarAsync(importacao, linhas, ct)).Motivo is { } motivo)
        {
            throw Erro.EstadoInvalido(motivo, "Valide a planilha novamente.");
        }

        await trabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.ImportacaoConfirmada, importacao, ct);
        return await EnfileirarAsync(
            importacao, TipoJob.ImportarAlunos, new ImportarAlunosParametros(importacao.PublicId, ignorarAvisos),
            importacao.DesfazerConfirmacao, ct);
    }

    public async Task CancelarAsync(Guid id, CancellationToken ct)
    {
        var importacao = await ObterVisivelAsync(id, ct);
        importacao.Cancelar(Agora);
        await trabalho.SalvarAsync(ct);
        await ApagarConteudoAsync(importacao, ct);
    }

    /// <summary>A rodada diária de cada cliente é o expurgo.</summary>
    public Task ExecutarAsync(CancellationToken ct) => ExpurgarAsync(ct);

    /// <summary>
    /// Minimização de dados: apaga linhas e arquivo do que terminou há mais de <see cref="Retencao"/> e cancela o
    /// que foi abandonado há mais de <see cref="RetencaoDaAbandonada"/>. Roda uma vez por dia e também a cada envio.
    /// </summary>
    private async Task ExpurgarAsync(CancellationToken ct)
    {
        foreach (var antiga in await importacoes.ListarParaExpurgoAsync(
            Agora - Retencao, Agora - RetencaoDaAbandonada, ct))
        {
            await ApagarConteudoAsync(antiga, ct);
        }
    }

    /// <summary>
    /// O arquivo sai primeiro: se não puder ser apagado, a importação não é marcada e a próxima rodada tenta de
    /// novo.
    /// </summary>
    private async Task ApagarConteudoAsync(ImportacaoAlunos importacao, CancellationToken ct)
    {
        try
        {
            await arquivo.ApagarAsync(importacao.PublicId, ct);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            log.LogError(excecao, "O arquivo da importação {Importacao} não foi apagado.", importacao.PublicId);
            return;
        }

        await trabalho.EmTransacaoAsync(
            async () =>
            {
                if (importacao.Estado is EstadoImportacao.Enviada or EstadoImportacao.Validada)
                {
                    importacao.Cancelar(Agora);
                }

                await importacoes.ApagarConteudoAsync(importacao.Id, ct);
                importacao.MarcarConteudoApagado();
                await trabalho.SalvarAsync(ct);
                return true;
            },
            ct);
    }

    private async Task<IReadOnlyDictionary<CampoImportacao, string>> ValidarAsync(
        ImportacaoAlunos importacao, SalvarMapeamentoRequest request, CancellationToken ct)
    {
        var colunas = (await importacoes.ColunasAsync(importacao.Id, ct))
            .Select(c => c.Nome)
            .ToHashSet(StringComparer.Ordinal);
        var recebido = new MapeamentoRecebido(request.Mapeamento ?? new Dictionary<string, string?>(), colunas);
        var resultado = await validador.ValidateAsync(recebido, ct);
        if (!resultado.IsValid)
        {
            throw Erro.Validacao(resultado.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()));
        }

        return recebido.Mapeamento
            .Where(p => p.Value is not null)
            .ToDictionary(p => MapeamentoImportacaoValidator.Campo(p.Key)!.Value, p => p.Value!);
    }

    /// <summary>
    /// Só depois do commit: o servidor de jobs não enxerga transação aberta. Se o job não entrar na fila,
    /// <paramref name="desfazer"/> devolve a importação a um estado do qual dá para tentar de novo ou cancelar.
    /// </summary>
    private async Task<Guid> EnfileirarAsync<TParametros>(
        ImportacaoAlunos importacao, TipoJob tipo, TParametros parametros, Action desfazer, CancellationToken ct)
        where TParametros : class
    {
        Guid jobId;
        try
        {
            jobId = await fila.EnfileirarAsync(
                new NovoJob<TParametros>(tipo, Referencia, importacao.PublicId, parametros), ct);
        }
        catch
        {
            desfazer();
            await trabalho.SalvarAsync(CancellationToken.None);
            throw;
        }

        await importacoes.DefinirJobAsync(importacao.Id, jobId, ct);
        return jobId;
    }

    private async Task<ImportacaoAlunos> ObterVisivelAsync(Guid id, CancellationToken ct)
    {
        _ = Tenant;
        var importacao = await importacoes.ObterAsync(id, ct);
        return importacao is not null && (contexto.UnidadeId is null || importacao.UnidadeId == contexto.UnidadeId)
            ? importacao
            : throw Erro.NaoEncontrado();
    }

    private Task AuditarAsync(string tipo, ImportacaoAlunos importacao, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(
                tipo, contexto.Usuario.Id, contexto.Usuario.EmpresaId, Tenant,
                Detalhe: $"importacao {importacao.PublicId}"),
            ct);
}
