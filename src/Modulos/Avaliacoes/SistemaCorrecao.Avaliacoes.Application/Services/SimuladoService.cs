using SistemaCorrecao.Avaliacoes.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Avaliacoes.Application.Factories;
using SistemaCorrecao.Avaliacoes.Application.Helpers;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Avaliacoes.Application.Services;

public sealed class SimuladoService(
    AcessoAoSimulado acesso,
    ISimuladoRepositorio simulados,
    IProvaRepositorio provas,
    IParticipanteRepositorio participantes,
    IDocumentoRepositorio documentos,
    IConsultaCadastros cadastros,
    IConsultaTemplates templates,
    IConsultaLeitura leitura,
    ISequenciaTenant sequencias,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IArmazenamentoArquivos armazenamento,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto) : ISimuladoService
{
    public const string OrdenacaoPadrao = "-periodoInicio";

    public async Task<ResultadoPaginado<SimuladoItemResponse>> ListarAsync(FiltroSimuladosRequest filtro, CancellationToken ct)
    {
        _ = acesso.Tenant;
        var unidade = contexto.UnidadeId;
        var pagina = await simulados.ListarAsync(
            ConsultaHelper.Interpretar(filtro, OrdenacaoPadrao),
            new FiltroDeSimulados(filtro.AnoLetivo, filtro.Situacao, filtro.Ativo ?? true, unidade),
            ct);
        if (pagina.Itens.Count == 0)
        {
            return new ResultadoPaginado<SimuladoItemResponse>([], pagina.Total, filtro.Pagina, filtro.Tamanho);
        }

        long[] ids = [.. pagina.Itens.Select(s => s.Id)];
        var fotografia = (await participantes.ContarPorTurmaAsync(ids, unidade, ct)).ToLookup(c => c.SimuladoId);
        var semFotografia = pagina.Itens
            .SelectMany(s => TurmasVisiveis(s).Where(t => fotografia[s.Id].All(c => c.TurmaId != t)))
            .Distinct()
            .ToArray();
        var elegiveis = await ElegiveisAsync(semFotografia, ct);
        var questoes = await provas.QuantidadeDeQuestoesAsync(ids, ct);
        var lidos = await leitura.CartoesLidosAsync(ids, unidade, ct);

        return new ResultadoPaginado<SimuladoItemResponse>(
            [.. pagina.Itens.Select(s =>
            {
                long[] turmas = [.. TurmasVisiveis(s)];
                var porTurma = fotografia[s.Id].ToDictionary(c => c.TurmaId, c => c.Quantidade);
                // Quem a leitura incluiu por uma turma que não é do simulado também participa.
                var total = turmas.Sum(t => porTurma.TryGetValue(t, out var n) ? n : elegiveis[t].Count())
                    + porTurma.Where(p => !turmas.Contains(p.Key)).Sum(p => p.Value);

                return new SimuladoItemResponse(
                    s.PublicId, s.Codigo, s.Nome, s.AnoLetivo, s.PeriodoInicio, s.PeriodoFim, s.Situacao, s.Ativo,
                    turmas.Length,
                    questoes.TryGetValue(s.Id, out var q) ? q : null,
                    lidos.GetValueOrDefault(s.Id),
                    total);
            })],
            pagina.Total,
            filtro.Pagina,
            filtro.Tamanho);
    }

    public async Task<SimuladoResponse> ObterAsync(Guid id, CancellationToken ct)
        => await DetalharAsync(await acesso.ObterAsync(id, ct), ct);

    public async Task<SimuladoCriadoResponse> CriarAsync(SalvarSimuladoRequest request, CancellationToken ct)
    {
        var tenant = acesso.Tenant;
        acesso.ExigirEscrita();
        var turmas = await ObterTurmasAsync(request.TurmaIds!, ct);
        ExigirAtivas(turmas);

        var simulado = SimuladoFactory.Create(
            tenant, await sequencias.ProximoAsync(Sequencias.Simulado, ct), request);
        simulado.DefinirTurmas([.. turmas.Select(t => (t.Id, t.UnidadeId))]);
        simulados.Adicionar(simulado);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Criacao, $"simulado {simulado.PublicId}", ct);

        return simulado.ToCriadoResponse();
    }

    public async Task<SimuladoResponse> AtualizarAsync(Guid id, SalvarSimuladoRequest request, CancellationToken ct)
    {
        var simulado = await acesso.ObterParaEscritaAsync(id, ct);
        AcessoAoSimulado.ExigirNaoEncerrado(simulado);

        var turmas = await ObterTurmasAsync(request.TurmaIds!, ct);
        var mudaTurmas = !simulado.TemAsMesmasTurmas(turmas.Select(t => t.Id));
        var rascunho = simulado.Situacao == SituacaoSimulado.Rascunho;
        if (!rascunho && (mudaTurmas || request.AnoLetivo != simulado.AnoLetivo))
        {
            throw Erro.EstadoInvalido("Turmas e ano letivo só mudam enquanto o simulado é rascunho.");
        }

        List<string> arquivosOrfaos = [];
        if (mudaTurmas)
        {
            ExigirAtivas(turmas);
            var removidas = simulado.DefinirTurmas([.. turmas.Select(t => (t.Id, t.UnidadeId))]).ToHashSet();
            foreach (var documento in await documentos.ListarAsync(simulado.Id, ct))
            {
                if (removidas.Contains(documento.TurmaId))
                {
                    documentos.Remover(documento);
                    arquivosOrfaos.Add(documento.Arquivo);
                }
                else
                {
                    documento.MarcarDesatualizado();
                }
            }

            foreach (var participante in await participantes.ListarAsync(simulado.Id, ct))
            {
                if (removidas.Contains(participante.TurmaId))
                {
                    participantes.Remover(participante);
                }
            }
        }

        simulado.Atualizar(
            request.Nome!, request.AnoLetivo!.Value, request.PeriodoInicio!.Value, request.PeriodoFim!.Value);
        await unidadeDeTrabalho.SalvarAsync(ct);
        foreach (var arquivo in arquivosOrfaos)
        {
            await armazenamento.ApagarAsync(arquivo, ct);
        }

        await AuditarAsync(TiposAuditoria.Alteracao, $"simulado {simulado.PublicId}", ct);

        return await DetalharAsync(simulado, ct);
    }

    public async Task ExcluirAsync(Guid id, CancellationToken ct)
    {
        var simulado = await acesso.ObterAsync(id, ct);
        acesso.ExigirEscrita();
        if (!simulado.Ativo)
        {
            return;
        }

        if (simulado.Situacao != SituacaoSimulado.Rascunho)
        {
            throw Erro.EstadoInvalido("Só rascunhos podem ser excluídos.");
        }

        simulado.Excluir();
        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Desativacao, $"simulado {simulado.PublicId}", ct);
    }

    public async Task<SituacaoResponse> TransicionarAsync(Guid id, TransicaoRequest request, CancellationToken ct)
    {
        var simulado = await acesso.ObterParaEscritaAsync(id, ct);
        var (de, para) = (simulado.Situacao, request.Para!.Value);
        if (!simulado.PodeTransicionarPara(para))
        {
            throw Erro.EstadoInvalido("Transição não permitida no estado atual.");
        }

        switch (de, para)
        {
            case (SituacaoSimulado.Rascunho, SituacaoSimulado.EmAplicacao):
                await ExigirProntoParaAplicarAsync(simulado, ct);
                break;
            case (SituacaoSimulado.EmAplicacao, SituacaoSimulado.Rascunho):
                await ExigirSemLeituraEmAndamentoAsync(simulado, ct);
                if ((await leitura.CartoesLidosAsync([simulado.Id], null, ct)).GetValueOrDefault(simulado.Id) > 0)
                {
                    throw Erro.EstadoInvalido("Já há cartões lidos.");
                }

                foreach (var documento in await documentos.ListarAsync(simulado.Id, ct))
                {
                    documento.MarcarDesatualizado();
                }

                break;
            case (SituacaoSimulado.EmAplicacao, SituacaoSimulado.Encerrado):
                await ExigirSemLeituraEmAndamentoAsync(simulado, ct);
                if (request.ConfirmarPendencias is not true)
                {
                    await ExigirSemPendenciasAsync(simulado, ct);
                }

                break;
        }

        simulado.Transicionar(para);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.TransicaoDeSimulado, $"simulado {simulado.PublicId}: {de} -> {para}", ct);

        return new SituacaoResponse(simulado.PublicId, simulado.Situacao);
    }

    private async Task ExigirProntoParaAplicarAsync(Simulado simulado, CancellationToken ct)
    {
        var prova = await provas.ObterDoSimuladoAsync(simulado.Id, ct);
        if (prova is not { GabaritoCompleto: true })
        {
            throw Erro.EstadoInvalido("Complete o gabarito antes de iniciar.");
        }

        var template = await templates.TemplatePorIdAsync(prova.TemplateId, ct);
        if (template is not { Situacao: SituacaoTemplate.Ativo })
        {
            throw Erro.EstadoInvalido("O template da prova não está ativo.");
        }

        long[] turmas = [.. simulado.Turmas.Select(t => t.TurmaId)];
        var elegiveis = await ElegiveisAsync(turmas, ct);
        if (turmas.Any(t => !elegiveis[t].Any()))
        {
            throw Erro.EstadoInvalido("Há turma sem aluno elegível.");
        }
    }

    /// <summary>Bloqueio, não pendência que se confirme: fora de aplicação o que está na fila se perde.</summary>
    private async Task ExigirSemLeituraEmAndamentoAsync(Simulado simulado, CancellationToken ct)
    {
        if (await leitura.LeituraEmAndamentoAsync(simulado.Id, ct))
        {
            throw Erro.Pendencias("Há cartões em leitura. Aguarde o processamento terminar.");
        }
    }

    private async Task ExigirSemPendenciasAsync(Simulado simulado, CancellationToken ct)
    {
        var p = await leitura.PendenciasAsync(simulado.Id, null, ct);
        string?[] partes =
        [
            Contar(p.EmRevisao, "cartão em revisão", "cartões em revisão"),
            Contar(p.AlertasAbertos, "alerta aberto", "alertas abertos"),
            Contar(p.Erros, "cartão com erro", "cartões com erro"),
        ];
        string[] pendentes = [.. partes.OfType<string>()];
        if (pendentes.Length > 0)
        {
            throw Erro.Pendencias($"Há {string.Join(", ", pendentes)}.");
        }

        static string? Contar(int n, string singular, string plural)
            => n == 0 ? null : $"{n} {(n == 1 ? singular : plural)}";
    }

    private async Task<SimuladoResponse> DetalharAsync(Simulado simulado, CancellationToken ct)
    {
        var unidade = contexto.UnidadeId;
        long[] ids = [.. TurmasVisiveis(simulado)];
        var turmas = await cadastros.TurmasPorIdAsync(ids, ct);
        var fotografia = (await participantes.ContarPorTurmaAsync([simulado.Id], unidade, ct))
            .ToDictionary(c => c.TurmaId, c => c.Quantidade);
        var elegiveis = await ElegiveisAsync([.. ids.Where(t => !fotografia.ContainsKey(t))], ct);
        var prova = await provas.ObterDoSimuladoAsync(simulado.Id, ct);
        var pendencias = await leitura.PendenciasAsync(simulado.Id, unidade, ct);
        var lidos = await leitura.CartoesLidosAsync([simulado.Id], unidade, ct);

        return new SimuladoResponse(
            simulado.PublicId,
            simulado.Codigo,
            simulado.Nome,
            simulado.AnoLetivo,
            simulado.PeriodoInicio,
            simulado.PeriodoFim,
            simulado.Situacao,
            simulado.Ativo,
            [.. turmas
                .OrderBy(t => t.UnidadeNome, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(t => t.Rotulo(), StringComparer.CurrentCultureIgnoreCase)
                .Select(t => t.ToResponse(fotografia.TryGetValue(t.Id, out var n) ? n : elegiveis[t.Id].Count()))],
            prova is not null,
            prova?.GabaritoCompleto ?? false,
            new PendenciasResponse(pendencias.EmRevisao, pendencias.AlertasAbertos, pendencias.Erros),
            lidos.GetValueOrDefault(simulado.Id),
            pendencias.EmRevisao,
            simulado.CriadoEm,
            simulado.AtualizadoEm);
    }

    private IEnumerable<long> TurmasVisiveis(Simulado simulado)
        => simulado.Turmas
            .Where(t => contexto.UnidadeId is null || t.UnidadeId == contexto.UnidadeId)
            .Select(t => t.TurmaId);

    private async Task<ILookup<long, AlunoRef>> ElegiveisAsync(IReadOnlyCollection<long> turmaIds, CancellationToken ct)
        => AlunosHelper.ElegiveisPorTurma(
            turmaIds.Count == 0 ? [] : await cadastros.AlunosDasTurmasAsync(turmaIds, ct));

    private async Task<IReadOnlyList<TurmaRef>> ObterTurmasAsync(IReadOnlyList<Guid> publicIds, CancellationToken ct)
    {
        Guid[] pedidas = [.. publicIds.Distinct()];
        var turmas = await cadastros.TurmasAsync(pedidas, ct);
        return turmas.Count == pedidas.Length
            ? turmas
            : throw Erro.Validacao("turmaIds", "Há turma que não existe.");
    }

    private static void ExigirAtivas(IReadOnlyList<TurmaRef> turmas)
    {
        if (turmas.Any(t => !t.Ativo))
        {
            throw Erro.Validacao("turmaIds", "Selecione somente turmas ativas.");
        }
    }

    private Task AuditarAsync(string tipo, string detalhe, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(
                tipo, contexto.Usuario.Id, contexto.Usuario.EmpresaId, contexto.TenantId, Detalhe: detalhe),
            ct);
}
