using ClosedXML.Excel;

namespace SistemaCorrecao.Testes.Integracao.Cadastros;

internal static class ApoioCadastros
{
    public const string Inep1 = "11111111";
    public const string Inep2 = "22222222";

    public static readonly string[] Cabecalho =
        ["MATRICULA", "NOME", "NASCIMENTO", "INEP", "TURMA", "ANO", "TURNO", "SITUACAO"];

    public static object Turma(
        string unidadeId, string nome = "B", string serie = "5º ano", int anoLetivo = 2027, string turno = "Matutino",
        bool? ativo = null)
        => new { unidadeId, anoLetivo, serie, nome, turno, ativo };

    public static object Aluno(
        string matricula, string turmaId, string nome = "Ana Beatriz Exemplo", string? dataNascimento = "2016-05-10",
        string? situacao = null, bool? ativo = null)
        => new { matricula, nome, dataNascimento, turmaId, situacao, ativo };

    public static async Task<string> CriarTurmaAsync(
        this HttpClient http, string unidadeId, string nome = "B", string serie = "5º ano", int anoLetivo = 2027)
        => (await http.Enviar("POST", "/turmas", Turma(unidadeId, nome, serie, anoLetivo)).Json(201)).Texto("id");

    public static async Task<string> CriarAlunoAsync(
        this HttpClient http, string turmaId, string matricula, string nome = "Ana Beatriz Exemplo")
        => (await http.Enviar("POST", "/alunos", Aluno(matricula, turmaId, nome)).Json(201)).Texto("id");

    public static string[] Erros(this JsonElement problema)
        => [.. problema.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];

    public static byte[] Planilha(IEnumerable<string[]> linhas, string[]? cabecalho = null)
    {
        using var livro = new XLWorkbook();
        var aba = livro.AddWorksheet("Alunos");
        var numero = 1;
        foreach (var linha in linhas.Prepend(cabecalho ?? Cabecalho))
        {
            for (var coluna = 0; coluna < linha.Length; coluna++)
            {
                aba.Cell(numero, coluna + 1).Value = linha[coluna];
            }

            numero++;
        }

        using var saida = new MemoryStream();
        livro.SaveAs(saida);
        return saida.ToArray();
    }

    public static string[] Linha(
        string matricula, string nome = "Aluno Exemplo", string inep = Inep1, string turma = "B",
        string nascimento = "2016-05-10", string situacao = "Ativo")
        => [matricula, nome, nascimento, inep, turma, "5º ano", "Matutino", situacao];

    public static MultipartFormDataContent Envio(byte[]? arquivo, string? anoLetivo = "2027")
    {
        var formulario = new MultipartFormDataContent();
        if (arquivo is not null)
        {
            formulario.Add(new ByteArrayContent(arquivo), "arquivo", "alunos.xlsx");
        }

        if (anoLetivo is not null)
        {
            formulario.Add(new StringContent(anoLetivo), "anoLetivo");
        }

        return formulario;
    }

    public static object Mapeamento(bool atualizarExistentes = false)
        => new
        {
            mapeamento = new Dictionary<string, string>
            {
                ["Matricula"] = "MATRICULA",
                ["Nome"] = "NOME",
                ["DataNascimento"] = "NASCIMENTO",
                ["Unidade"] = "INEP",
                ["Turma"] = "TURMA",
                ["Serie"] = "ANO",
                ["Turno"] = "TURNO",
                ["Situacao"] = "SITUACAO",
            },
            atualizarExistentes,
        };

    public static async Task<string> EnviarPlanilhaAsync(this HttpClient http, params string[][] linhas)
        => (await http.Enviar("POST", "/importacoes-alunos", Envio(Planilha(linhas))).Json(201)).Texto("id");

    public static async Task<JsonElement> EsperarImportacaoAsync(this HttpClient http, string id, string estado)
    {
        var ct = TestContext.Current.CancellationToken;
        var atual = string.Empty;
        for (var i = 0; i < 300; i++)
        {
            var importacao = await http.Enviar("GET", $"/importacoes-alunos/{id}").Json(200);
            atual = importacao.Texto("estado");
            if (atual == estado)
            {
                return importacao;
            }

            await Task.Delay(100, ct);
        }

        Assert.Fail($"A importação ficou em {atual}; esperado {estado}.");
        return default;
    }

    public static async Task<JsonElement> ValidarImportacaoAsync(
        this HttpClient http, string id, bool atualizarExistentes = false)
    {
        await http.Enviar("PUT", $"/importacoes-alunos/{id}/mapeamento", Mapeamento(atualizarExistentes)).Json(202);
        return await http.EsperarImportacaoAsync(id, "Validada");
    }
}
