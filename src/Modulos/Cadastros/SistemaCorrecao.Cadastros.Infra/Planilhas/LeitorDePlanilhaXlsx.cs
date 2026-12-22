using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using SistemaCorrecao.Cadastros.Application.Portas;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Cadastros.Infra.Planilhas;

public sealed class LeitorDePlanilhaXlsx(LimitesDePlanilha limites) : ILeitorDePlanilha
{
    public Planilha Ler(Stream conteudo)
    {
        ConferirPacote(conteudo);
        XLWorkbook livro;
        try
        {
            livro = new XLWorkbook(conteudo);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            throw Invalida("Não foi possível ler a planilha.");
        }

        using (livro)
        {
            return Ler(livro.Worksheets.First());
        }
    }

    private Planilha Ler(IXLWorksheet aba)
    {
        // Coluna sem título não entra; título repetido fica com a primeira.
        var cabecalho = aba.Row(1).CellsUsed()
            .Select(c => (Numero: c.Address.ColumnNumber, Titulo: Titulo(c)))
            .Where(c => c.Titulo is not null)
            .DistinctBy(c => c.Titulo, StringComparer.Ordinal)
            .ToList();
        if (cabecalho.Count == 0)
        {
            throw Invalida("A primeira aba precisa ter o cabeçalho na linha 1.");
        }

        if (cabecalho.Count > limites.MaximoDeColunas)
        {
            throw Invalida($"A planilha tem mais de {limites.MaximoDeColunas} colunas.");
        }

        var linhas = new List<LinhaDePlanilha>();
        foreach (var linha in aba.RowsUsed().Where(l => l.RowNumber() > 1))
        {
            var valores = cabecalho.Select(c => Texto(linha.Cell(c.Numero))).ToList();
            if (valores.All(v => v is null))
            {
                continue;
            }

            if (linhas.Count == limites.MaximoDeLinhas)
            {
                throw Invalida($"A planilha tem mais de {limites.MaximoDeLinhas} linhas.");
            }

            linhas.Add(new LinhaDePlanilha(linha.RowNumber(), valores));
        }

        return linhas.Count > 0
            ? new Planilha([.. cabecalho.Select(c => c.Titulo!)], linhas)
            : throw Invalida("A planilha não tem linhas de aluno.");
    }

    /// <summary>
    /// Confere o tipo pelo conteúdo (zip com <c>xl/workbook.xml</c>) e o tamanho real descompactado, lendo cada
    /// entrada: o tamanho declarado no zip não é confiável.
    /// </summary>
    private void ConferirPacote(Stream conteudo)
    {
        try
        {
            using var zip = new ZipArchive(conteudo, ZipArchiveMode.Read, leaveOpen: true);
            if (zip.GetEntry("xl/workbook.xml") is null)
            {
                throw NaoEhXlsx();
            }

            var buffer = new byte[81920];
            long total = 0;
            foreach (var entrada in zip.Entries)
            {
                using var fluxo = entrada.Open();
                int lidos;
                while ((lidos = fluxo.Read(buffer)) > 0)
                {
                    total += lidos;
                    if (total > limites.MaximoDescompactado)
                    {
                        throw Erro.ArquivoGrande("A planilha é grande demais para ser processada.");
                    }
                }
            }
        }
        catch (InvalidDataException)
        {
            throw NaoEhXlsx();
        }

        conteudo.Position = 0;
    }

    /// <summary>O título é o nome da coluna no mapeamento, que tem limite de tamanho.</summary>
    private static string? Titulo(IXLCell celula)
        => Texto(celula) is { Length: > ImportacaoColuna.NomeMaximo } longo
            ? longo[..ImportacaoColuna.NomeMaximo].TrimEnd()
            : Texto(celula);

    private static string? Texto(IXLCell celula)
    {
        var valor = celula.HasFormula ? celula.CachedValue : celula.Value;
        var texto = valor.Type switch
        {
            XLDataType.Blank or XLDataType.Error => null,
            XLDataType.Number => Numero(valor.GetNumber(), celula.Style.NumberFormat.Format),
            XLDataType.DateTime => valor.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => valor.ToString(CultureInfo.InvariantCulture),
        };
        return string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
    }

    /// <summary>
    /// Todos os dígitos, sem notação científica nem separador de milhar. Só o formato de zeros à esquerda
    /// ("000000") é respeitado, porque faz parte da matrícula.
    /// </summary>
    private static string Numero(double numero, string formato)
        => numero.ToString(
            formato.Length > 0 && formato.All(c => c == '0') ? formato : "0.###############",
            CultureInfo.InvariantCulture);

    private static ErroAplicacaoException NaoEhXlsx() => Erro.TipoNaoSuportado("Envie uma planilha XLSX.");

    private static ErroAplicacaoException Invalida(string mensagem) => Erro.Validacao("arquivo", mensagem);
}
