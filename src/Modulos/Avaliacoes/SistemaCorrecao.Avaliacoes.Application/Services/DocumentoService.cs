using System.Globalization;
using System.Text;
using SistemaCorrecao.Avaliacoes.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Avaliacoes.Application.Helpers;
using SistemaCorrecao.Avaliacoes.Application.Jobs;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Avaliacoes.Application.Services;

public sealed class DocumentoService(
    AcessoAoSimulado acesso,
    ISimuladoRepositorio simulados,
    IProvaRepositorio provas,
    IDocumentoRepositorio documentos,
    IConsultaCadastros cadastros,
    IConsultaTemplates templates,
    IFilaJobs fila,
    IArmazenamentoArquivos armazenamento,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto) : IDocumentoService
{
    private const string ReferenciaDoJob = "Simulado";

    public async Task<Guid> SolicitarAsync(Guid simuladoId, GerarDocumentosRequest request, CancellationToken ct)
    {
        var simulado = await acesso.ObterAsync(simuladoId, ct);
        AcessoAoSimulado.ExigirNaoExcluido(simulado);
        AcessoAoSimulado.ExigirNaoEncerrado(simulado);
        var tipo = Enum.Parse<TipoDocumento>(request.Tipo!);
        var prova = await provas.ObterDoSimuladoAsync(simulado.Id, ct)
            ?? throw Erro.Validacao("prova", "Defina a prova antes de gerar os documentos.");

        var turmas = await SelecionarTurmasAsync(simulado, request.TurmaIds, ct);
        var elegiveis = AlunosHelper.ElegiveisPorTurma(
            await cadastros.AlunosDasTurmasAsync([.. turmas.Select(t => t.Id)], ct));
        if (turmas.FirstOrDefault(t => !elegiveis[t.Id].Any()) is { } vazia)
        {
            throw Erro.Validacao("turmaIds", $"A turma {vazia.Rotulo()} não tem aluno elegível.");
        }

        if (tipo == TipoDocumento.Cartoes)
        {
            var template = await templates.TemplatePorIdAsync(prova.TemplateId, ct);
            if (template is not { TemMaster: true })
            {
                throw Erro.Validacao("templateId", "O template não tem a imagem master.");
            }

            if (prova.LayoutVersaoId is null && template.LayoutPublicadoId is null)
            {
                throw Erro.Validacao("templateId", "O template não tem layout publicado.");
            }
        }

        var jobId = await fila.EnfileirarAsync(
            new NovoJob<GerarDocumentosParametros>(
                tipo == TipoDocumento.Cartoes ? TipoJob.GerarCartoes : TipoJob.GerarListaPresenca,
                ReferenciaDoJob,
                simulado.PublicId,
                new(simulado.Id, tipo, [.. turmas.Select(t => t.Id).Order()])),
            ct);
        await AuditarAsync(
            TiposAuditoria.GeracaoDeDocumentos, $"simulado {simulado.PublicId}: {tipo}, {turmas.Count} turma(s)", ct);

        return jobId;
    }

    public async Task<IReadOnlyList<DocumentoResponse>> ListarAsync(Guid simuladoId, CancellationToken ct)
    {
        var simulado = await acesso.ObterAsync(simuladoId, ct);
        var (lista, turmas) = await VisiveisAsync(simulado, null, ct);
        if (lista.Count == 0)
        {
            return [];
        }

        var elegiveis = AlunosHelper.ElegiveisPorTurma(await cadastros.AlunosDasTurmasAsync([.. turmas.Keys], ct));

        return
        [
            .. lista
                .Select(d =>
                {
                    var turma = turmas[d.TurmaId];
                    var daTurma = elegiveis[d.TurmaId].ToList();
                    var mudou = d.Desatualizado
                        || turma.AtualizadoEm > d.GeradoEm
                        || daTurma.Count != d.QuantidadeAlunos
                        || daTurma.Any(a => a.AtualizadoEm > d.GeradoEm);
                    return d.ToResponse(turma, mudou);
                })
                .OrderBy(d => d.UnidadeNome, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(d => d.TurmaNome, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(d => d.Tipo, StringComparer.Ordinal),
        ];
    }

    public async Task<DownloadDeDocumento> BaixarAsync(Guid documentoId, CancellationToken ct)
    {
        _ = acesso.Tenant;
        var documento = await documentos.ObterAsync(documentoId, ct);
        if (documento is null || (contexto.UnidadeId is { } unidade && documento.UnidadeId != unidade))
        {
            throw Erro.NaoEncontrado();
        }

        var simulado = await simulados.ObterPorIdAsync(documento.SimuladoId, ct) ?? throw Erro.NaoEncontrado();
        var turma = (await cadastros.TurmasPorIdAsync([documento.TurmaId], ct)).FirstOrDefault()
            ?? throw Erro.NaoEncontrado();
        var arquivo = await armazenamento.AbrirAsync(documento.Arquivo, ct) ?? throw Erro.NaoEncontrado();
        await AuditarAsync(TiposAuditoria.DownloadDeDocumento, $"documento {documento.PublicId}", ct);

        return new DownloadDeDocumento(arquivo, $"{Prefixo(documento.Tipo)}-s{simulado.Codigo}-t{turma.Codigo}.pdf");
    }

    public async Task<ZipDeDocumentos> MontarZipAsync(Guid simuladoId, string? tipo, CancellationToken ct)
    {
        var filtro = tipo switch
        {
            null or "" => (TipoDocumento?)null,
            nameof(TipoDocumento.Cartoes) => TipoDocumento.Cartoes,
            nameof(TipoDocumento.ListaPresenca) => TipoDocumento.ListaPresenca,
            _ => throw Erro.Validacao("tipo", "O tipo é Cartoes ou ListaPresenca."),
        };
        var simulado = await acesso.ObterAsync(simuladoId, ct);
        var (lista, turmas) = await VisiveisAsync(simulado, filtro, ct);
        if (lista.Count == 0)
        {
            throw Erro.NaoEncontrado();
        }

        var itens = lista
            .OrderBy(d => turmas[d.TurmaId].UnidadeNome, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(d => turmas[d.TurmaId].Codigo)
            .Select(d =>
            {
                var turma = turmas[d.TurmaId];
                var nome = $"{Prefixo(d.Tipo)}-t{turma.Codigo}-{NomeDeArquivo(turma.Rotulo())}.pdf";
                return new ItemDoZip($"{NomeDeArquivo(turma.UnidadeNome)}/{nome}", d.Arquivo);
            })
            .ToList();
        var sufixo = filtro is { } t ? Prefixo(t) : "documentos";
        await AuditarAsync(
            TiposAuditoria.DownloadDeDocumento, $"simulado {simulado.PublicId}: zip de {itens.Count} documento(s)", ct);

        return new ZipDeDocumentos($"simulado-{simulado.Codigo}-{sufixo}.zip", itens);
    }

    private static string Prefixo(TipoDocumento tipo) => tipo == TipoDocumento.Cartoes ? "cartoes" : "presenca";

    /// <summary>Nome de pasta ou arquivo sem acento, separador ou caractere especial (nada de zip slip).</summary>
    public static string NomeDeArquivo(string texto)
    {
        // Forma de compatibilidade: além dos acentos, "5º" vira "5o".
        var semAcento = texto.Normalize(NormalizationForm.FormKD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : ' ');
        var nome = string.Join('-', new string([.. semAcento]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return nome.Length == 0 ? "sem-nome" : nome;
    }

    /// <summary>Documentos das turmas do simulado que o usuário vê.</summary>
    private async Task<(IReadOnlyList<Documento> Documentos, IReadOnlyDictionary<long, TurmaRef> Turmas)> VisiveisAsync(
        Simulado simulado, TipoDocumento? tipo, CancellationToken ct)
    {
        long[] ids = [.. TurmasDoUsuario(simulado)];
        var turmas = (await cadastros.TurmasPorIdAsync(ids, ct)).ToDictionary(t => t.Id);
        var lista = (await documentos.ListarAsync(simulado.Id, ct))
            .Where(d => turmas.ContainsKey(d.TurmaId) && (tipo is null || d.Tipo == tipo))
            .ToList();
        return (lista, turmas);
    }

    private IEnumerable<long> TurmasDoUsuario(Simulado simulado)
        => simulado.Turmas
            .Where(t => contexto.UnidadeId is null || t.UnidadeId == contexto.UnidadeId)
            .Select(t => t.TurmaId);

    private async Task<IReadOnlyList<TurmaRef>> SelecionarTurmasAsync(
        Simulado simulado, IReadOnlyList<Guid>? pedidas, CancellationToken ct)
    {
        var visiveis = await cadastros.TurmasPorIdAsync([.. TurmasDoUsuario(simulado)], ct);
        if (pedidas is not { Count: > 0 })
        {
            return visiveis.Count > 0
                ? visiveis
                : throw Erro.Validacao("turmaIds", "O simulado não tem turma.");
        }

        var escolhidas = visiveis.Where(t => pedidas.Contains(t.PublicId)).ToList();
        return escolhidas.Count == pedidas.Distinct().Count()
            ? escolhidas
            : throw Erro.Validacao("turmaIds", "Há turma que não faz parte do simulado.");
    }

    private Task AuditarAsync(string tipo, string detalhe, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(
                tipo, contexto.Usuario.Id, contexto.Usuario.EmpresaId, contexto.TenantId, Detalhe: detalhe),
            ct);
}
