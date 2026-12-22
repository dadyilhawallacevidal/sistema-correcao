using System.Globalization;
using SistemaCorrecao.Avaliacoes.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Avaliacoes.Application.Factories;
using SistemaCorrecao.Avaliacoes.Application.Helpers;
using SistemaCorrecao.Avaliacoes.Application.Portas;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Avaliacoes.Application.Jobs;

/// <summary>Só ids e o tipo: nada de dado pessoal no job.</summary>
public sealed record GerarDocumentosParametros(long SimuladoId, TipoDocumento Tipo, long[] TurmaIds);

/// <summary>
/// Um PDF por turma (cartões ou lista de presença). Idempotente: o arquivo e o registro de cada turma são
/// substituídos, e cada turma é salva ao terminar.
/// </summary>
public sealed class GerarDocumentosJob(
    ISimuladoRepositorio simulados,
    IProvaRepositorio provas,
    IParticipanteRepositorio participantes,
    IDocumentoRepositorio documentos,
    IConsultaCadastros cadastros,
    IConsultaTemplates templates,
    IConsultaLeitura leitura,
    IParticipacaoAvaliacoes participacao,
    IGeradorDeDocumentos gerador,
    IArmazenamentoArquivos armazenamento,
    IClienteAtual cliente,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IContextoAtual atual,
    TimeProvider relogio) : IJob<GerarDocumentosParametros>
{
    private static readonly StringComparer PorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    private sealed record Modelo(ModeloDeImpressao Impressao, int CodigoQr, long LayoutVersaoId);

    public async Task ExecutarAsync(GerarDocumentosParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var simulado = await simulados.ObterPorIdAsync(parametros.SimuladoId, ct);
        if (simulado is not { Ativo: true } || simulado.Situacao == SituacaoSimulado.Encerrado)
        {
            throw new FalhaPermanenteException("O simulado não está disponível para gerar documentos.");
        }

        var prova = await provas.ObterDoSimuladoAsync(simulado.Id, ct)
            ?? throw new FalhaPermanenteException("Defina a prova antes de gerar os documentos.");

        // Turmas que saíram do simulado (ou da unidade de quem pediu) depois do pedido ficam de fora.
        long[] turmaIds = [.. simulado.Turmas
            .Where(t => parametros.TurmaIds.Contains(t.TurmaId)
                && (atual.UnidadeId is null || t.UnidadeId == atual.UnidadeId))
            .Select(t => t.TurmaId)];
        var turmas = await cadastros.TurmasPorIdAsync(turmaIds, ct);
        // O instante da leitura dos dados: o que mudar a partir daqui deixa o documento desatualizado.
        var geradoEm = relogio.GetUtcNow().UtcDateTime;
        var alunos = AlunosHelper.ElegiveisPorTurma(await cadastros.AlunosDasTurmasAsync(turmaIds, ct));
        await contexto.DefinirTotalAsync(turmas.Sum(t => alunos[t.Id].Count()), ct);

        var modelo = parametros.Tipo == TipoDocumento.Cartoes ? await CarregarModeloAsync(prova, ct) : null;
        var clienteId = (await cliente.ObterAsync(ct)).PublicId;
        var existentes = (await documentos.ListarAsync(simulado.Id, ct))
            .Where(d => d.Tipo == parametros.Tipo)
            .ToDictionary(d => d.TurmaId);
        var fotografia = modelo is null
            ? []
            : (await participantes.ListarAsync(simulado.Id, ct)).ToDictionary(p => p.AlunoId);

        foreach (var turma in turmas.OrderBy(t => t.UnidadeNome, PorNome).ThenBy(t => t.Rotulo(), PorNome))
        {
            AlunoRef[] daTurma = [.. alunos[turma.Id].OrderBy(a => a.Nome, PorNome).ThenBy(a => a.Matricula, StringComparer.Ordinal)];
            if (daTurma.Length == 0)
            {
                continue;
            }

            var pdf = modelo is null
                ? gerador.ListaDePresenca(Cabecalho(simulado, turma), [.. daTurma.Select(a => new AlunoDaLista(a.Matricula, a.Nome))])
                : gerador.Cartoes(modelo.Impressao, [.. daTurma.Select(a => Cartao(modelo, simulado, turma, a))]);

            var chave = ChaveArquivo.Do(
                clienteId,
                "simulados",
                simulado.PublicId,
                "documentos",
                $"{parametros.Tipo.ToString().ToLowerInvariant()}-{turma.PublicId}.pdf");
            var arquivo = await armazenamento.SalvarAsync(chave, pdf.Conteudo, ct);

            if (!existentes.TryGetValue(turma.Id, out var documento))
            {
                documento = DocumentoFactory.Create(
                    simulado.TenantId, simulado.Id, parametros.Tipo, turma.Id, turma.UnidadeId);
                documentos.Adicionar(documento);
            }

            documento.RegistrarGeracao(
                pdf.Paginas, daTurma.Length, arquivo.Tamanho, chave, geradoEm, modelo?.LayoutVersaoId);

            if (modelo is not null)
            {
                await FotografarAsync(simulado, turma, daTurma, fotografia, ct);
            }

            await unidadeDeTrabalho.SalvarAsync(ct);
            await contexto.AvancarAsync(daTurma.Length, 0, ct);
        }
    }

    private async Task<Modelo> CarregarModeloAsync(Prova prova, CancellationToken ct)
    {
        var template = await templates.TemplatePorIdAsync(prova.TemplateId, ct)
            ?? throw new FalhaPermanenteException("O template da prova não existe.");
        var layoutId = prova.LayoutVersaoId
            ?? await participacao.FixarLayoutAsync(
                prova.SimuladoId,
                template.LayoutPublicadoId ?? throw new FalhaPermanenteException("O template não tem layout publicado."),
                ct);

        var modelo = await templates.ModeloDeCartaoAsync(template.Id, layoutId, ct);
        var master = await armazenamento.LerBytesAsync(modelo.ArquivoMaster, ct)
            ?? throw new FalhaPermanenteException("Falha ao ler o master.");

        return new Modelo(
            new ModeloDeImpressao(master, modelo.Layout.Largura, modelo.Layout.Altura, modelo.Posicoes),
            template.CodigoQr,
            layoutId);
    }

    /// <summary>Fotografia dos participantes da turma (contrato, 1.3). Quem já tem cartão válido nunca sai.</summary>
    private async Task FotografarAsync(
        Simulado simulado,
        TurmaRef turma,
        IReadOnlyList<AlunoRef> daTurma,
        Dictionary<long, SimuladoParticipante> fotografia,
        CancellationToken ct)
    {
        foreach (var aluno in daTurma)
        {
            if (fotografia.TryGetValue(aluno.Id, out var participante))
            {
                participante.Mover(turma.Id, turma.UnidadeId);
            }
            else
            {
                participante = ParticipanteFactory.Create(
                    simulado.TenantId, simulado.Id, aluno.Id, turma.Id, turma.UnidadeId);
                participantes.Adicionar(participante);
                fotografia[aluno.Id] = participante;
            }
        }

        var presentes = daTurma.Select(a => a.Id).ToHashSet();
        List<SimuladoParticipante> sobrando =
            [.. fotografia.Values.Where(p => p.TurmaId == turma.Id && !presentes.Contains(p.AlunoId))];
        if (sobrando.Count > 0 && simulado.Situacao == SituacaoSimulado.EmAplicacao)
        {
            var comCartao = (await leitura.CartoesValidosAsync(simulado.Id, null, ct)).Select(c => c.AlunoId).ToHashSet();
            sobrando.RemoveAll(p => comCartao.Contains(p.AlunoId));
        }

        foreach (var participante in sobrando)
        {
            participantes.Remover(participante);
            fotografia.Remove(participante.AlunoId);
        }
    }

    private static CartaoImpresso Cartao(Modelo modelo, Simulado simulado, TurmaRef turma, AlunoRef aluno) => new(
        QrDoCartao.Montar(modelo.CodigoQr, turma.UnidadeCodigo, turma.Codigo, simulado.Codigo, aluno.Matricula),
        aluno.Nome,
        aluno.Matricula,
        turma.Rotulo(),
        turma.UnidadeNome);

    private static CabecalhoDaLista Cabecalho(Simulado simulado, TurmaRef turma) => new(
        simulado.Nome,
        simulado.Codigo,
        simulado.PeriodoInicio,
        simulado.PeriodoFim,
        turma.Rotulo(),
        turma.Turno.ToString(),
        turma.UnidadeNome);
}
