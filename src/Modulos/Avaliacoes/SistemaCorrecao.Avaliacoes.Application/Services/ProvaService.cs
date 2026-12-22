using SistemaCorrecao.Avaliacoes.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Avaliacoes.Application.Factories;
using SistemaCorrecao.Avaliacoes.Application.Portas;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Avaliacoes.Application.Services;

public sealed class ProvaService(
    AcessoAoSimulado acesso,
    IProvaRepositorio provas,
    IDocumentoRepositorio documentos,
    IConsultaTemplates templates,
    IConsultaLeitura leitura,
    ICorrecao correcao,
    INomesDeUsuarios nomes,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto,
    TimeProvider relogio) : IProvaService
{
    public async Task<ProvaResponse> ObterAsync(Guid simuladoId, CancellationToken ct)
    {
        var simulado = await acesso.ObterAsync(simuladoId, ct);
        var prova = await provas.ObterDoSimuladoAsync(simulado.Id, ct) ?? throw Erro.NaoEncontrado();
        return await ResponderAsync(prova, ct);
    }

    public async Task<ProvaResponse> SalvarAsync(Guid simuladoId, SalvarProvaRequest request, CancellationToken ct)
    {
        var simulado = await acesso.ObterParaEscritaAsync(simuladoId, ct);
        if (simulado.Situacao != SituacaoSimulado.Rascunho)
        {
            throw Erro.EstadoInvalido("A prova só muda enquanto o simulado é rascunho.");
        }

        var template = await templates.TemplateAsync(request.TemplateId!.Value, ct);
        if (template is not { Tipo: TipoTemplate.Prova, Situacao: SituacaoTemplate.Ativo })
        {
            throw Erro.Validacao("templateId", "Escolha um template de prova ativo.");
        }

        ExigirCompatibilidade(template, request.QtdAlternativas!.Value, request.QtdQuestoes!.Value);

        var prova = await provas.ObterDoSimuladoAsync(simulado.Id, ct);
        if (prova is null)
        {
            prova = ProvaFactory.Create(acesso.Tenant, simulado.Id);
            provas.Adicionar(prova);
        }

        var alternativas = request.QtdAlternativas!.Value;
        if (prova.Definir(template.Id, alternativas, [.. request.Questoes!.Select(q => ProvaFactory.CreateQuestao(q, alternativas))]))
        {
            foreach (var documento in await documentos.ListarAsync(simulado.Id, ct))
            {
                documento.MarcarDesatualizado();
            }
        }

        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync($"simulado {simulado.PublicId}: gabarito salvo", ct);

        return await ResponderAsync(prova, ct);
    }

    public async Task<QuestaoAlteradaResponse> AtualizarQuestaoAsync(
        Guid simuladoId, int numero, AtualizarQuestaoRequest request, CancellationToken ct)
    {
        var simulado = await acesso.ObterParaEscritaAsync(simuladoId, ct);
        AcessoAoSimulado.ExigirNaoEncerrado(simulado);
        var prova = await provas.ObterDoSimuladoAsync(simulado.Id, ct) ?? throw Erro.NaoEncontrado();
        var questao = prova.Questao(numero) ?? throw Erro.NaoEncontrado();

        var iniciado = simulado.Situacao == SituacaoSimulado.EmAplicacao;
        var motivo = TextoHelper.Opcional(request.Motivo);
        if (iniciado && motivo is null)
        {
            throw Erro.Validacao("motivo", "Informe o motivo da alteração.");
        }

        var antes = questao.Dados;
        var depois = Alterar(antes, request, prova.QtdAlternativas, iniciado);
        ExigirPesosCoerentes(prova, antes, depois, iniciado);

        var mudancas = ProvaQuestaoHistorico.Comparar(antes, depois);
        if (mudancas.Count == 0)
        {
            // Repetir a alteração é o que consome um recálculo que não entrou na fila.
            return new QuestaoAlteradaResponse(questao.ToResponse(), await RecalcularPendenteAsync(prova, ct));
        }

        prova.AlterarQuestao(questao, depois, recalcular: iniciado);
        if (motivo is not null)
        {
            var agora = relogio.GetUtcNow().UtcDateTime;
            provas.Adicionar(mudancas.Select(m => ProvaFactory.CreateHistorico(
                acesso.Tenant, prova.Id, numero, m, motivo, contexto.Usuario.Id, agora)));
        }

        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync($"simulado {simulado.PublicId}: questão {numero} alterada", ct);

        return new QuestaoAlteradaResponse(questao.ToResponse(), await RecalcularPendenteAsync(prova, ct));
    }

    public async Task<ResultadoPaginado<HistoricoResponse>> HistoricoAsync(
        Guid simuladoId, FiltroHistoricoRequest filtro, CancellationToken ct)
    {
        var simulado = await acesso.ObterAsync(simuladoId, ct);
        var prova = await provas.ObterDoSimuladoAsync(simulado.Id, ct);
        if (prova is null)
        {
            return new ResultadoPaginado<HistoricoResponse>([], 0, filtro.Pagina, filtro.Tamanho);
        }

        var pagina = await provas.ListarHistoricoAsync(prova.Id, ConsultaHelper.Interpretar(filtro, "-em"), ct);
        var usuarios = await nomes.ObterAsync([.. pagina.Itens.Select(h => h.UsuarioId).Distinct()], ct);

        return new ResultadoPaginado<HistoricoResponse>(
            [.. pagina.Itens.Select(h => h.ToResponse(usuarios.GetValueOrDefault(h.UsuarioId, string.Empty)))],
            pagina.Total,
            filtro.Pagina,
            filtro.Tamanho);
    }

    /// <summary>
    /// O pedido vai depois de salvar, fora de transação; o marcador só sai depois que ele entra na fila. Sem cartão
    /// lido não há o que recalcular.
    /// </summary>
    private async Task<Guid?> RecalcularPendenteAsync(Prova prova, CancellationToken ct)
    {
        if (!prova.RecalculoPendente)
        {
            return null;
        }

        var lidos = await leitura.CartoesLidosAsync([prova.SimuladoId], null, ct);
        Guid? jobId = lidos.GetValueOrDefault(prova.SimuladoId) > 0
            ? await correcao.SolicitarAsync(prova.SimuladoId, null, ct)
            : null;
        await provas.ConcluirRecalculoAsync(prova.SimuladoId, prova.Revisao, ct);
        return jobId;
    }

    private static DadosDaQuestao Alterar(
        DadosDaQuestao atual, AtualizarQuestaoRequest request, int qtdAlternativas, bool iniciado)
    {
        var novo = atual;
        if (request.GabaritoInformado)
        {
            if (request.Gabarito is null)
            {
                if (iniciado)
                {
                    throw Erro.Validacao("gabarito", "Iniciada a aplicação, o gabarito não pode ficar vazio.");
                }

                novo = novo with { Gabarito = null };
            }
            else
            {
                novo = novo with
                {
                    Gabarito = RegrasGabarito.Letra(request.Gabarito, qtdAlternativas)
                        ?? throw Erro.Validacao(
                            "gabarito", $"\"{request.Gabarito}\" é inválida: a prova tem {qtdAlternativas} respostas."),
                };
            }
        }

        if (request.DisciplinaInformada)
        {
            novo = novo with { Disciplina = request.Disciplina!.Trim() };
        }

        if (request.AssuntoInformado)
        {
            novo = novo with { Assunto = TextoHelper.Opcional(request.Assunto) };
        }

        if (request.PesoInformado)
        {
            novo = novo with { Peso = request.Peso };
        }

        return request.Anulada is { } anulada ? novo with { Anulada = anulada } : novo;
    }

    private static void ExigirPesosCoerentes(Prova prova, DadosDaQuestao antes, DadosDaQuestao depois, bool iniciado)
    {
        if (iniciado && (antes.Peso is null) != (depois.Peso is null))
        {
            throw Erro.Validacao("peso", "Iniciada a aplicação, não se cria nem remove peso.");
        }

        var pesos = prova.Questoes.Select(q => q.Numero == antes.Numero ? depois.Peso : q.Peso);
        if (!RegrasGabarito.PesosCoerentes(pesos))
        {
            throw Erro.Validacao("peso", "Todas as questões precisam de peso, ou nenhuma.");
        }
    }

    private static void ExigirCompatibilidade(TemplateRef template, int qtdAlternativas, int qtdQuestoes)
    {
        Dictionary<string, string[]> erros = [];
        if (qtdAlternativas != template.QtdAlternativas)
        {
            erros["qtdAlternativas"] = [$"O template tem {template.QtdAlternativas} respostas por questão."];
        }

        if (qtdQuestoes != template.QtdQuestoes)
        {
            erros["qtdQuestoes"] = [$"O template tem {template.QtdQuestoes} questões."];
        }

        if (erros.Count > 0)
        {
            throw Erro.Validacao(erros);
        }
    }

    private async Task<ProvaResponse> ResponderAsync(Prova prova, CancellationToken ct)
    {
        var template = await templates.TemplatePorIdAsync(prova.TemplateId, ct) ?? throw Erro.NaoEncontrado();
        var layout = prova.LayoutVersaoId is { } id ? (await templates.LayoutAsync(id, ct))?.PublicId : null;
        return prova.ToResponse(template, layout);
    }

    private Task AuditarAsync(string detalhe, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(
                TiposAuditoria.EdicaoDeGabarito,
                contexto.Usuario.Id,
                contexto.Usuario.EmpresaId,
                contexto.TenantId,
                Detalhe: detalhe),
            ct);
}
