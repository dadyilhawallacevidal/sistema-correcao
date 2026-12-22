using ClosedXML.Excel;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Csv;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Resultados.Application.Helpers;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Application.Services;

/// <summary>Uma linha por participante, com as mesmas colunas no CSV e no XLSX (item 68).</summary>
public sealed class ExportacaoDeResultados(
    IParticipantesDoSimulado participantes,
    IConsultaAvaliacoes avaliacoes,
    IResultadoRepositorio resultados,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto) : IExportacaoDeResultados
{
    public const string TipoXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string Planilha = "Resultados";

    private static readonly string[] Colunas =
    [
        "matricula", "nome", "unidade", "turma", "situacao", "motivo", "nota", "acertos", "erros", "brancos",
        "rasuras", "anuladas",
    ];

    private sealed record Tabela(string NomeDoArquivo, IReadOnlyList<string> Cabecalho, IReadOnlyList<object?[]> Linhas);

    public async Task<ArquivoExportado> CsvAsync(Guid simuladoId, FiltroEscopoRequest filtro, CancellationToken ct)
    {
        var tabela = await MontarAsync(simuladoId, filtro, "csv", ct);
        var csv = new CsvEscritor().Linha(tabela.Cabecalho);
        foreach (var linha in tabela.Linhas)
        {
            csv.Linha(linha);
        }

        return new ArquivoExportado(csv.ParaBytes(), CsvEscritor.TipoConteudo, tabela.NomeDoArquivo);
    }

    public async Task<ArquivoExportado> XlsxAsync(Guid simuladoId, FiltroEscopoRequest filtro, CancellationToken ct)
    {
        var tabela = await MontarAsync(simuladoId, filtro, "xlsx", ct);
        using var pasta = new XLWorkbook();
        var planilha = pasta.Worksheets.Add(Planilha);
        for (var coluna = 0; coluna < tabela.Cabecalho.Count; coluna++)
        {
            planilha.Cell(1, coluna + 1).Value = tabela.Cabecalho[coluna];
        }

        for (var linha = 0; linha < tabela.Linhas.Count; linha++)
        {
            for (var coluna = 0; coluna < tabela.Linhas[linha].Length; coluna++)
            {
                // Texto atribuído assim nunca vira fórmula, mesmo começando com "=".
                planilha.Cell(linha + 2, coluna + 1).Value = tabela.Linhas[linha][coluna] switch
                {
                    null => Blank.Value,
                    decimal numero => numero,
                    int numero => numero,
                    var valor => valor.ToString(),
                };
            }
        }

        planilha.Row(1).Style.Font.Bold = true;
        planilha.Column(Array.IndexOf(Colunas, "nota") + 1).Style.NumberFormat.Format = "0.00";
        planilha.SheetView.FreezeRows(1);
        // Largura fixa: o ajuste automático mede fontes, que o servidor pode não ter.
        planilha.Columns(1, Colunas.Length).Width = 14;
        planilha.Column(Array.IndexOf(Colunas, "nome") + 1).Width = 40;
        planilha.Column(Array.IndexOf(Colunas, "unidade") + 1).Width = 30;

        using var saida = new MemoryStream();
        pasta.SaveAs(saida);
        return new ArquivoExportado(saida.ToArray(), TipoXlsx, tabela.NomeDoArquivo);
    }

    private async Task<Tabela> MontarAsync(
        Guid simuladoId, FiltroEscopoRequest filtro, string extensao, CancellationToken ct)
    {
        var dados = await participantes.CarregarAsync(simuladoId, ct);
        var lista = dados.Participantes
            .Where(p => (filtro.UnidadeId is null || p.UnidadePublicId == filtro.UnidadeId)
                && (filtro.TurmaId is null || p.Turma.PublicId == filtro.TurmaId))
            .OrderBy(p => p.Aluno.Nome, TextoPtBrHelper.Ordem)
            .ThenBy(p => p.Aluno.Matricula, StringComparer.Ordinal)
            .ToList();

        var prova = await avaliacoes.ProvaAsync(dados.Simulado.Id, ct);
        var questoes = prova?.Questoes.Select(q => q.Numero).Order().ToList() ?? [];
        var respostas = lista.Count == 0
            ? []
            : (await resultados.ListarRespostasAsync(dados.Simulado.Id, [.. lista.Select(p => p.Aluno.Id)], ct))
                .ToDictionary(r => (r.AlunoId, r.Numero));

        var turma = filtro.TurmaId is null ? null : lista.FirstOrDefault()?.Turma;
        var nome = $"resultados-s{dados.Simulado.Codigo}{(turma is null ? string.Empty : $"-t{turma.Codigo}")}.{extensao}";

        await auditoria.RegistrarAsync(
            new EventoAuditoria(
                TiposAuditoria.DownloadDeCsv,
                contexto.Usuario.Id,
                contexto.Usuario.EmpresaId,
                contexto.TenantId,
                Detalhe: $"resultados em {extensao} do simulado {dados.Simulado.Codigo}"),
            ct);

        return new Tabela(
            nome,
            [.. Colunas, .. questoes.Select(n => $"q{n:00}")],
            [.. lista.Select(p => (object?[])
            [
                p.Aluno.Matricula,
                p.Aluno.Nome,
                p.UnidadeNome,
                p.TurmaNome,
                p.Situacao.ToString(),
                p.Resultado?.Motivo,
                p.Resultado?.Nota,
                p.Resultado?.Acertos,
                p.Resultado?.Erros,
                p.Resultado?.Brancos,
                p.Resultado?.Rasuras,
                p.Resultado?.Anuladas,
                .. questoes.Select(n => Texto(respostas.GetValueOrDefault((p.Aluno.Id, n)))),
            ])]);
    }

    /// <summary>Letra, <c>BRANCO</c> ou <c>RASURA</c>; vazio sem resultado corrigido.</summary>
    private static string? Texto(RespostaGravada? resposta) => resposta?.Tipo switch
    {
        null => null,
        TipoResposta.Letra => resposta.Letra?.ToString(),
        TipoResposta.Branco => "BRANCO",
        _ => "RASURA",
    };
}
