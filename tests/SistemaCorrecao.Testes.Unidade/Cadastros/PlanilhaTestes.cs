using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using SistemaCorrecao.Cadastros.Application.Helpers;
using SistemaCorrecao.Cadastros.Application.Portas;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Infra.Planilhas;
using SistemaCorrecao.Compartilhado.Erros;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Cadastros;

public class PlanilhaTestes
{
    private static LeitorDePlanilhaXlsx Leitor(int linhas = 50_000, long descompactado = 100 * 1024 * 1024)
        => new(new LimitesDePlanilha(linhas, MaximoDeColunas: 10, descompactado));

    private static MemoryStream Xlsx(Action<IXLWorksheet> preencher)
    {
        using var livro = new XLWorkbook();
        preencher(livro.AddWorksheet("Alunos"));
        livro.AddWorksheet("Outra").Cell(1, 1).Value = "ignorada";
        var saida = new MemoryStream();
        livro.SaveAs(saida);
        saida.Position = 0;
        return saida;
    }

    [Fact]
    public void Ler_PrimeiraAba_DeveDevolverCabecalhoELinhasNaoVazias()
    {
        using var xlsx = Xlsx(aba =>
        {
            aba.Cell(1, 1).Value = " MATRICULA ";
            aba.Cell(1, 3).Value = "NOME";
            aba.Cell(1, 4).Value = "NOME";
            aba.Cell(2, 1).Value = "A1";
            aba.Cell(2, 3).Value = "  Ana  ";
            aba.Cell(4, 3).Value = "Bia";
            aba.Cell(5, 2).Value = "coluna sem título";
        });

        var planilha = Leitor().Ler(xlsx);

        Assert.Equal(["MATRICULA", "NOME"], planilha.Colunas);
        Assert.Equal([2, 4], planilha.Linhas.Select(l => l.Numero));
        Assert.Equal(new[] { "A1", "Ana" }, planilha.Linhas[0].Valores);
        Assert.Equal(new[] { null, "Bia" }, planilha.Linhas[1].Valores);
    }

    [Fact]
    public void Ler_CelulasNumericasEDeData_DeveDevolverTextoSemNotacaoCientifica()
    {
        using var xlsx = Xlsx(aba =>
        {
            aba.Cell(1, 1).Value = "MATRICULA";
            aba.Cell(1, 2).Value = "CODIGO";
            aba.Cell(1, 3).Value = "NASCIMENTO";
            aba.Cell(1, 4).Value = "FORMULA";
            aba.Cell(2, 1).Value = 201900447100123d;
            aba.Cell(2, 2).Value = 42;
            aba.Cell(2, 2).Style.NumberFormat.Format = "000000";
            aba.Cell(2, 3).Value = new DateTime(2016, 3, 12);
            aba.Cell(2, 4).FormulaA1 = "=\"x\"&\"y\"";
        });

        var valores = Leitor().Ler(xlsx).Linhas.Single().Valores;

        Assert.Equal(new[] { "201900447100123", "000042", "2016-03-12" }, valores.Take(3));
    }

    [Fact]
    public void Ler_AcimaDoLimiteDeLinhas_DeveFalharNoArquivo()
    {
        using var xlsx = Xlsx(aba =>
        {
            aba.Cell(1, 1).Value = "MATRICULA";
            for (var i = 2; i <= 5; i++)
            {
                aba.Cell(i, 1).Value = i;
            }
        });

        var erro = Assert.Throws<ErroAplicacaoException>(() => Leitor(linhas: 3).Ler(xlsx));

        Assert.Contains("arquivo", erro.Errors!.Keys);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ler_SemCabecalhoOuSemLinhas_DeveFalharNoArquivo(bool comCabecalho)
    {
        using var xlsx = Xlsx(aba =>
        {
            if (comCabecalho)
            {
                aba.Cell(1, 1).Value = "MATRICULA";
            }
        });

        Assert.Contains("arquivo", Assert.Throws<ErroAplicacaoException>(() => Leitor().Ler(xlsx)).Errors!.Keys);
    }

    [Fact]
    public void Ler_QueNaoEXlsx_DeveResponderTipoNaoSuportado()
    {
        var zipQualquer = new MemoryStream();
        using (var zip = new ZipArchive(zipQualquer, ZipArchiveMode.Create, leaveOpen: true))
        {
            zip.CreateEntry("leia.txt");
        }

        foreach (var conteudo in new[] { new MemoryStream(Encoding.UTF8.GetBytes("a;b\n1;2\n")), zipQualquer, new MemoryStream() })
        {
            conteudo.Position = 0;
            var erro = Assert.Throws<ErroAplicacaoException>(() => Leitor().Ler(conteudo));
            Assert.Equal((415, "tipo-nao-suportado"), (erro.Status, erro.Codigo));
        }
    }

    [Fact]
    public void Ler_GrandeDemaisDescompactada_DeveResponderArquivoGrande()
    {
        using var xlsx = Xlsx(aba =>
        {
            aba.Cell(1, 1).Value = "MATRICULA";
            aba.Cell(2, 1).Value = "1";
        });

        var erro = Assert.Throws<ErroAplicacaoException>(() => Leitor(descompactado: 100).Ler(xlsx));

        Assert.Equal(413, erro.Status);
    }

    [Fact]
    public void Sugerir_PelosTitulos_DeveLigarCadaCampoAUmaColuna()
    {
        var sugestao = SugestaoDeMapeamentoHelper.Sugerir(
            ["Matrícula", "NOME DO ALUNO", "data_nasc", "INEP", "Escola", "TURMA", "Ano", "turno", "Situação", "RG"]);

        Assert.Equal(
            new Dictionary<CampoImportacao, string>
            {
                [CampoImportacao.Matricula] = "Matrícula",
                [CampoImportacao.Nome] = "NOME DO ALUNO",
                [CampoImportacao.DataNascimento] = "data_nasc",
                [CampoImportacao.Unidade] = "INEP",
                [CampoImportacao.Turma] = "TURMA",
                [CampoImportacao.Serie] = "Ano",
                [CampoImportacao.Turno] = "turno",
                [CampoImportacao.Situacao] = "Situação",
            },
            sugestao);
    }
}
