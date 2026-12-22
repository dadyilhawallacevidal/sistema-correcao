using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OmrEngine.Imaging;
using PDFtoImage;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Contracts;

// PDFtoImage declara plataformas suportadas; os testes rodam em desktop e servidor.
#pragma warning disable CA1416

namespace SistemaCorrecao.Testes.Integracao.Avaliacoes;

public sealed class DocumentosTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string[] Campos(JsonElement problema)
        => [.. problema.Em("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];

    private static async Task<JsonElement> AteTerminarAsync(HttpClient http, string jobId)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var job = await http.Enviar("GET", $"/jobs/{jobId}").Json(200);
            if (job.Texto("estado") is "Concluido" or "Falhou")
            {
                return job;
            }

            Assert.True(DateTime.UtcNow < limite, $"Job não terminou: {job.GetRawText()}");
            await Task.Delay(100, Ct);
        }
    }

    private static async Task<JsonElement> GerarAsync(Cenario c, HttpClient http, string simulado, string tipo, params Guid[] turmas)
    {
        using var resposta = await http.Enviar("POST", $"/simulados/{simulado}/documentos", new { tipo, turmaIds = turmas });
        var corpo = await resposta.Content.ReadAsStringAsync(Ct);
        Assert.True((int)resposta.StatusCode == 202, corpo);
        var jobId = JsonDocument.Parse(corpo).RootElement.Texto("jobId");
        Assert.Equal($"/api/v1/jobs/{jobId}", resposta.Headers.Location!.OriginalString);
        var job = await AteTerminarAsync(http, jobId);
        Assert.True(job.Texto("estado") == "Concluido", job.GetRawText());
        return job;
    }

    private static async Task<(byte[] Conteudo, HttpResponseMessage Resposta)> BaixarAsync(HttpClient http, string rota)
    {
        var resposta = await http.Enviar("GET", rota);
        var conteudo = await resposta.Content.ReadAsByteArrayAsync(Ct);
        Assert.True((int)resposta.StatusCode == 200, $"{rota}: {(int)resposta.StatusCode}");
        Assert.Contains("no-store", resposta.Headers.CacheControl!.ToString(), StringComparison.Ordinal);
        return (conteudo, resposta);
    }

    /// <summary>Como a leitura fará (contrato, 4.2): 200 dpi em tons de cinza e o decodificador do motor.</summary>
    private static List<string?> QrDeCadaPagina(byte[] pdf)
    {
        var decodificador = new ZXingQrDecoder();
        List<string?> textos = [];
        for (var pagina = 0; pagina < Conversion.GetPageCount(pdf); pagina++)
        {
            using var png = new MemoryStream();
            Conversion.SavePng(png, pdf, page: pagina, options: new RenderOptions(Dpi: 200, Grayscale: true));
            textos.Add(decodificador.Decodificar(png.ToArray()));
        }

        return textos;
    }

    [Fact]
    public async Task Gera_um_pdf_de_cartoes_por_turma_com_o_qr_de_cada_aluno()
    {
        await using var c = await Cenario.CriarAsync(Api, M, comJobs: true);
        var id = await c.CriarComProvaAsync();
        await c.TransicionarAsync(id, "EmAplicacao");

        var job = await GerarAsync(c, c.Operador, id, "Cartoes");

        Assert.Equal(("GerarCartoes", 5, 5), (job.Texto("tipo"), job.Em("total").GetInt32(), job.Em("processados").GetInt32()));
        var documentos = (await c.Operador.Enviar("GET", $"/simulados/{id}/documentos").Json(200)).EnumerateArray().ToList();
        Assert.Equal(["5º ano A", "5º ano B"], documentos.Select(d => d.Texto("turmaNome")).Order());
        var daA = documentos.Single(d => d.Texto("turmaId") == c.TurmaA.PublicId.ToString());
        Assert.Equal(("Cartoes", 3, false), (daA.Texto("tipo"), daA.Em("paginas").GetInt32(), daA.Em("desatualizado").GetBoolean()));
        Assert.Equal(c.TurmaA.UnidadeNome, daA.Texto("unidadeNome"));

        var (pdf, resposta) = await BaixarAsync(c.Operador, $"/documentos/{daA.Texto("id")}/conteudo");
        Assert.Equal("application/pdf", resposta.Content.Headers.ContentType!.MediaType);
        Assert.Equal("cartoes-s1-t3.pdf", resposta.Content.Headers.ContentDisposition!.FileName);
        Assert.Equal(daA.Em("tamanhoBytes").GetInt64(), pdf.Length);
        // Uma página por aluno, em ordem de nome, sem o transferido.
        Assert.Equal(
            [
                $"1;34;{c.TurmaA.UnidadeCodigo};3;1;2027001",
                $"1;34;{c.TurmaA.UnidadeCodigo};3;1;2027002",
                $"1;34;{c.TurmaA.UnidadeCodigo};3;1;2027003",
            ],
            QrDeCadaPagina(pdf));
        // O master entra uma vez só, por mais páginas que haja.
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(System.Text.Encoding.Latin1.GetString(pdf), "/Subtype /Image"));

        var daB = documentos.Single(d => d.Texto("turmaId") == c.TurmaB.PublicId.ToString());
        var (pdfB, _) = await BaixarAsync(c.Operador, $"/documentos/{daB.Texto("id")}/conteudo");
        Assert.Equal(
            [$"1;34;{c.TurmaB.UnidadeCodigo};4;1;2027004", $"1;34;{c.TurmaB.UnidadeCodigo};4;1;2027005"],
            QrDeCadaPagina(pdfB));

        // A geração fotografa os participantes e fixa o layout (RN-34).
        var prova = await c.Operador.Enviar("GET", $"/simulados/{id}/prova").Json(200);
        Assert.Equal(c.Layout.PublicId.ToString(), prova.Texto("layoutVersaoId"));
        await using var escopo = await c.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var participantes = await escopo.ServiceProvider.GetRequiredService<IConsultaAvaliacoes>()
            .ParticipantesAsync(await c.IdInternoAsync(id), Ct);
        Assert.Equal(5, participantes.Count);
        Assert.Equal(3, participantes.Count(p => p.TurmaId == c.TurmaA.Id && p.UnidadeId == c.TurmaA.UnidadeId));

        var (zip, respostaZip) = await BaixarAsync(c.Operador, $"/simulados/{id}/documentos/zip");
        Assert.Equal("application/zip", respostaZip.Content.Headers.ContentType!.MediaType);
        Assert.Equal("simulado-1-documentos.zip", respostaZip.Content.Headers.ContentDisposition!.FileName);
        using var arquivo = new ZipArchive(new MemoryStream(zip));
        // Uma pasta por unidade, sem acento nem separador no nome.
        var entradas = arquivo.Entries.Select(e => e.FullName.Split('/')).OrderBy(p => p[1], StringComparer.Ordinal).ToList();
        Assert.Equal(["cartoes-t3-5o-ano-A.pdf", "cartoes-t4-5o-ano-B.pdf"], entradas.Select(p => p[1]));
        Assert.Equal(["Escola-a11", "Escola-a12"], entradas.Select(p => p[0]));
    }

    [Fact]
    public async Task Regerar_substitui_o_documento_e_tira_quem_saiu()
    {
        await using var c = await Cenario.CriarAsync(Api, M, comJobs: true);
        var id = await c.CriarComProvaAsync("Prova", c.TurmaA);
        await c.TransicionarAsync(id, "EmAplicacao");
        await GerarAsync(c, c.Operador, id, "Cartoes");
        var antes = (await c.Operador.Enviar("GET", $"/simulados/{id}/documentos").Json(200))[0];

        // Ana é transferida e Bruno já teve cartão lido: regerar tira os dois do PDF, mas Bruno segue participante.
        var ana = c.Fonte.Alunos.Single(a => a.Aluno.Matricula == "2027001");
        var bruno = c.Fonte.Alunos.Single(a => a.Aluno.Matricula == "2027002");
        foreach (var aluno in new[] { ana, bruno })
        {
            c.Fonte.Alunos.Remove(aluno);
            c.Fonte.Alunos.Add((aluno.Tenant, aluno.Aluno with { Situacao = SituacaoAluno.Transferido, AtualizadoEm = DateTime.UtcNow }));
        }

        c.Fonte.Cartoes.Add(new CartaoValido(1, Guid.NewGuid(), bruno.Aluno.Id, EstadoCartao.Lido, [], []));
        Assert.True((await c.Operador.Enviar("GET", $"/simulados/{id}/documentos").Json(200))[0].Em("desatualizado").GetBoolean());

        await GerarAsync(c, c.Operador, id, "Cartoes", c.TurmaA.PublicId);

        var depois = (await c.Operador.Enviar("GET", $"/simulados/{id}/documentos").Json(200)).EnumerateArray().ToList();
        var documento = Assert.Single(depois);
        Assert.Equal(antes.Texto("id"), documento.Texto("id"));
        Assert.Equal((1, false), (documento.Em("paginas").GetInt32(), documento.Em("desatualizado").GetBoolean()));
        await using var escopo = await c.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var participantes = await escopo.ServiceProvider.GetRequiredService<IConsultaAvaliacoes>()
            .ParticipantesAsync(await c.IdInternoAsync(id), Ct);
        Assert.Equal(
            new[] { bruno.Aluno.Id, c.Fonte.Alunos.Single(a => a.Aluno.Matricula == "2027003").Aluno.Id }.Order(),
            participantes.Select(p => p.AlunoId).Order());
    }

    [Fact]
    public async Task Mudar_as_turmas_do_rascunho_remove_o_documento_da_que_saiu()
    {
        await using var c = await Cenario.CriarAsync(Api, M, comJobs: true);
        var id = await c.CriarComProvaAsync();
        await GerarAsync(c, c.Operador, id, "Cartoes");

        await c.Gestor.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado("Prova", c.TurmaA)).Json(200);

        var documentos = (await c.Operador.Enviar("GET", $"/simulados/{id}/documentos").Json(200)).EnumerateArray().ToList();
        Assert.True(Assert.Single(documentos).Em("desatualizado").GetBoolean());
        var lista = await c.Gestor.Enviar("GET", "/simulados").Json(200);
        Assert.Equal(3, lista.Em("itens")[0].Em("participantes").GetInt32());
    }

    [Fact]
    public async Task Gera_a_lista_de_presenca_sem_fotografar_participantes()
    {
        await using var c = await Cenario.CriarAsync(Api, M, comJobs: true);
        var id = await c.CriarComProvaAsync("Prova", c.TurmaA);
        foreach (var i in Enumerable.Range(1, 40))
        {
            c.NovoAluno(c.TurmaA, $"Aluno de nome bem comprido para testar o corte da coluna número {i:00}", $"L{i:00}");
        }

        var job = await GerarAsync(c, c.Operador, id, "ListaPresenca");

        Assert.Equal("GerarListaPresenca", job.Texto("tipo"));
        var documento = (await c.Operador.Enviar("GET", $"/simulados/{id}/documentos").Json(200))[0];
        Assert.Equal(("ListaPresenca", 2), (documento.Texto("tipo"), documento.Em("paginas").GetInt32()));
        var (pdf, resposta) = await BaixarAsync(c.Operador, $"/documentos/{documento.Texto("id")}/conteudo");
        Assert.Equal("presenca-s1-t3.pdf", resposta.Content.Headers.ContentDisposition!.FileName);
        Assert.Equal(2, Conversion.GetPageCount(pdf));
        await using var escopo = await c.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        Assert.Empty(await escopo.ServiceProvider.GetRequiredService<IConsultaAvaliacoes>()
            .ParticipantesAsync(await c.IdInternoAsync(id), Ct));

        var (zip, _) = await BaixarAsync(c.Operador, $"/simulados/{id}/documentos/zip?tipo=ListaPresenca");
        using var arquivo = new ZipArchive(new MemoryStream(zip));
        Assert.EndsWith("presenca-t3-5o-ano-A.pdf", Assert.Single(arquivo.Entries).FullName, StringComparison.Ordinal);
        await c.Operador.Enviar("GET", $"/simulados/{id}/documentos/zip?tipo=Cartoes").Json(404);
    }

    [Fact]
    public async Task Pedidos_que_nao_dao_para_gerar_respondem_400_ou_409()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var semProva = await c.CriarSimuladoAsync("Sem prova");
        var id = await c.CriarComProvaAsync();
        var rota = $"/simulados/{id}/documentos";
        object Pedido(string tipo = "Cartoes", params Guid[] turmas) => new { tipo, turmaIds = turmas };

        Assert.Equal(["prova"], Campos(await c.Operador.Enviar("POST", $"/simulados/{semProva}/documentos", Pedido()).Json(400)));
        Assert.Equal(["tipo"], Campos(await c.Operador.Enviar("POST", rota, Pedido("Capas")).Json(400)));
        Assert.Equal(["tipo"], Campos(await c.Operador.Enviar("POST", rota, new { }).Json(400)));
        Assert.Equal(["turmaIds"], Campos(await c.Operador.Enviar("POST", rota, Pedido("Cartoes", Guid.NewGuid())).Json(400)));
        await c.Operador.Enviar("POST", "/simulados/abc/documentos", Pedido()).Json(400);
        await c.Operador.Enviar("GET", "/simulados/abc/documentos").Json(400);
        await c.Operador.Enviar("GET", "/documentos/abc/conteudo").Json(400);
        Assert.Equal(["tipo"], Campos(await c.Operador.Enviar("GET", $"{rota}/zip?tipo=Capas").Json(400)));
        await c.Operador.Enviar("GET", $"{rota}/zip").Json(404);
        await c.Operador.Enviar("GET", $"/documentos/{Guid.NewGuid()}/conteudo").Json(404);
        Assert.Empty((await c.Operador.Enviar("GET", rota).Json(200)).EnumerateArray());

        var semMaster = c.NovoTemplate(temMaster: false);
        await c.Gestor.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito(semMaster.PublicId)).Json(200);
        Assert.Equal(["templateId"], Campos(await c.Operador.Enviar("POST", rota, Pedido()).Json(400)));

        c.Fonte.Alunos.RemoveAll(a => a.Aluno.TurmaId == c.TurmaB.Id);
        var semAluno = await c.Operador.Enviar("POST", rota, Pedido("ListaPresenca")).Json(400);
        Assert.Equal(["turmaIds"], Campos(semAluno));

        await c.Gestor.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito()).Json(200);
        await c.TransicionarAsync(await RemoverTurmaBAsync(c, id), "EmAplicacao");
        await c.TransicionarAsync(id, "Encerrado");
        await c.Operador.Enviar("POST", rota, Pedido()).Json(409);
    }

    [Fact]
    public async Task Operador_restrito_so_gera_e_ve_os_documentos_da_propria_unidade()
    {
        await using var c = await Cenario.CriarAsync(Api, M, comJobs: true);
        var id = await c.CriarComProvaAsync();
        await GerarAsync(c, c.Operador, id, "Cartoes", c.TurmaB.PublicId);
        var daB = (await c.Operador.Enviar("GET", $"/simulados/{id}/documentos").Json(200))[0].Texto("id");

        Assert.Empty((await c.Restrito.Enviar("GET", $"/simulados/{id}/documentos").Json(200)).EnumerateArray());
        await c.Restrito.Enviar("GET", $"/documentos/{daB}/conteudo").Json(404);
        await c.Restrito.Enviar("GET", $"/simulados/{id}/documentos/zip").Json(404);
        Assert.Equal(["turmaIds"], Campos(await c.Restrito.Enviar(
            "POST", $"/simulados/{id}/documentos", new { tipo = "Cartoes", turmaIds = new[] { c.TurmaB.PublicId } }).Json(400)));

        var job = await GerarAsync(c, c.Restrito, id, "Cartoes");

        Assert.Equal(3, job.Em("total").GetInt32());
        var vistos = (await c.Restrito.Enviar("GET", $"/simulados/{id}/documentos").Json(200)).EnumerateArray().ToList();
        Assert.Equal(c.TurmaA.PublicId.ToString(), Assert.Single(vistos).Texto("turmaId"));
        Assert.Equal(2, (await c.Operador.Enviar("GET", $"/simulados/{id}/documentos").Json(200)).GetArrayLength());
    }

    [Fact]
    public async Task Perfil_insuficiente_responde_403()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarComProvaAsync();

        await c.Leitor.Enviar("POST", $"/simulados/{id}/documentos", new { tipo = "Cartoes" }).Json(403);
        await c.Leitor.Enviar("GET", $"/simulados/{id}/documentos").Json(403);
        await c.Leitor.Enviar("GET", $"/documentos/{Guid.NewGuid()}/conteudo").Json(403);
        await c.Leitor.Enviar("GET", $"/simulados/{id}/documentos/zip").Json(403);
    }

    /// <summary>Volta o simulado a ter só a turma A (a B ficou sem alunos).</summary>
    private static async Task<string> RemoverTurmaBAsync(Cenario c, string id)
    {
        await c.Gestor.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado("Prova", c.TurmaA)).Json(200);
        return id;
    }
}
