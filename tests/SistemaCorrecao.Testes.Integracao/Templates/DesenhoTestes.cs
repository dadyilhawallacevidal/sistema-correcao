using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>Contrato <c>api-desenho</c>: endpoints, erros, permissões e auditoria.</summary>
public sealed class DesenhoTestes(ApiFixture api) : TesteDeDesenho(api)
{
    [Fact]
    public async Task Obtem_salva_previsualiza_e_recupera_o_desenho()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var operador = fabrica.Como(M.Multi.Http);
        var id = await CriarDesenhadoAsync(http);
        var rota = $"/templates/{id}/desenho";

        var vazio = await operador.Enviar("GET", rota).Json(200);
        Assert.Equal(0, vazio.Em("revisao").GetInt32());
        Assert.Empty(vazio.Em("documento.elementos").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, vazio.Em("atualizadoEm").ValueKind);
        Assert.Equal(JsonValueKind.Null, vazio.Em("importadoDe").ValueKind);
        Assert.Equal(
            ["ausente", "deficiente", "abandono", "transferido"],
            vazio.Em("perfil.flags").EnumerateArray().Select(f => f.GetString()));
        Assert.Equal(string.Empty, vazio.Texto("perfil.letrasCodigo"));
        Assert.True(vazio.Em("logos.cliente").GetBoolean());
        Assert.True(vazio.Em("logos.empresa").GetBoolean());
        Assert.Contains("componente-obrigatorio", Codigos(vazio));
        Assert.Equal((1240, 1754), await PngAsync(operador, $"{rota}/previa"));

        // Um rascunho com problemas é gravado e os devolve (US2.4).
        var incompleto = await SalvarAsync(http, id, 0, Desenhos.Documento(Desenhos.Qr()));
        Assert.Equal(1, incompleto.Em("revisao").GetInt32());
        Assert.Contains("componente-obrigatorio", Codigos(incompleto));

        var salvo = await SalvarAsync(http, id, 1, Desenhos.Padrao());
        Assert.Equal(2, salvo.Em("revisao").GetInt32());
        Assert.False(salvo.Em("importado").GetBoolean());
        Assert.Empty(salvo.Em("problemas").EnumerateArray());
        var relido = await operador.Enviar("GET", rota).Json(200);
        Assert.Equal(salvo.Em("documento").GetRawText(), relido.Em("documento").GetRawText());
        Assert.Equal(7, relido.Em("documento.elementos").GetArrayLength());
        Assert.True((await http.Enviar("GET", $"/templates/{id}").Json(200)).Em("temDesenho").GetBoolean());

        using (var previa = await operador.Enviar("GET", $"{rota}/previa"))
        {
            Assert.Equal(200, (int)previa.StatusCode);
            var cache = previa.Headers.CacheControl!;
            Assert.True(cache is { Private: true, NoStore: true }, cache.ToString());
        }

        Assert.Contains("template 40: desenho salvo", await AuditoriaAsync(fabrica));
    }

    [Fact]
    public async Task Recusa_corpo_invalido_revisao_antiga_e_desenho_com_problemas()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarDesenhadoAsync(http);
        var rota = $"/templates/{id}/desenho";
        var documento = Desenhos.Json(Desenhos.Padrao());

        foreach (var (corpo, campo) in new (object, string)[]
        {
            (new { documento }, "revisao"),
            (new { revisao = 0 }, "documento"),
        })
        {
            var invalido = await http.Enviar("PUT", rota, corpo).Json(400);
            Assert.True(invalido.Em("errors").TryGetProperty(campo, out _), invalido.GetRawText());
        }

        var foraDoEsquema = await http
            .Enviar("PUT", rota, new { revisao = 0, documento = new { versaoEsquema = 9 } })
            .Json(400);
        Assert.Equal("validacao", foraDoEsquema.Texto("codigo"));
        var aninhado = await http.Enviar("PUT", rota, new
        {
            revisao = 0,
            documento = new
            {
                versaoEsquema = 1,
                pagina = new { largura = 2480, altura = 3508 },
                elementos = new[] { new { tipo = "Qr", id = "qr", x = 100, y = 100, largura = 540 } },
            },
        }).Json(400);
        Assert.True(
            aninhado.Em("errors").TryGetProperty("documento.elementos[0].altura", out _), aninhado.GetRawText());
        var semMotivo = await http.Enviar("POST", $"{rota}/renderizar", new { revisao = 0, motivo = "x" }).Json(400);
        Assert.True(semMotivo.Em("errors").TryGetProperty("motivo", out _), semMotivo.GetRawText());
        await http.Enviar("POST", $"{rota}/importar-de/{id}", new { }).Json(400);

        var fora = new ElementoRetangulo("fora", 2400, 100, 300, 100, 3);
        var salvo = await SalvarAsync(http, id, 0, Desenhos.Padrao(fora));
        Assert.Contains("fora-da-pagina", Codigos(salvo));

        foreach (var (metodo, sufixo, corpo) in new (string, string, object)[]
        {
            ("PUT", "", new { revisao = 0, documento }),
            ("POST", "/renderizar", new { revisao = 0, motivo = "Primeira" }),
            ("POST", $"/importar-de/{id}", new { revisao = 0 }),
        })
        {
            var conflito = await http.Enviar(metodo, $"{rota}{sufixo}", corpo).Json(409);
            Assert.Equal("conflito", conflito.Texto("codigo"));
        }

        var comProblemas = await http
            .Enviar("POST", $"{rota}/renderizar", new { revisao = 1, motivo = "Primeira" })
            .Json(409);
        Assert.Equal("estado-invalido", comProblemas.Texto("codigo"));
        Assert.True(comProblemas.Em("errors").TryGetProperty("elementos.fora", out _), comProblemas.GetRawText());
        Assert.Empty((await http.Enviar("GET", $"/templates/{id}/layouts").Json(200)).EnumerateArray());
    }

    [Fact]
    public async Task Recusa_origem_arquivo_tipo_sem_desenho_uso_e_geracao_em_andamento()
    {
        await using var fabrica = FabricaSemServidorDeJobs();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarDesenhadoAsync(http);
        await SalvarAsync(http, id, 0, Desenhos.Padrao());
        var deArquivo = await CriarAsync(http);
        var qse = (await http.Enviar("POST", "/templates", Cadastro(37, "Questionário", 70, 9, "Qse")).Json(201))
            .Texto("id");

        async Task Recusado(string metodo, string rota, object? corpo = null)
            => Assert.Equal("estado-invalido", (await http.Enviar(metodo, rota, corpo).Json(409)).Texto("codigo"));

        var documento = Desenhos.Json(Desenhos.Padrao());
        var renderizar = new { revisao = 0, motivo = "Primeira" };
        var importar = new { revisao = 0 };

        // Origem Arquivo: lê e não grava.
        await http.Enviar("GET", $"/templates/{deArquivo}/desenho").Json(200);
        await Recusado("PUT", $"/templates/{deArquivo}/desenho", new { revisao = 0, documento });
        await Recusado("POST", $"/templates/{deArquivo}/desenho/renderizar", renderizar);
        await Recusado("POST", $"/templates/{deArquivo}/desenho/importar-de/{id}", importar);

        // Só prova tem desenho, também como origem.
        await Recusado("GET", $"/templates/{qse}/desenho");
        await Recusado("GET", $"/templates/{qse}/desenho/previa");
        await Recusado("PUT", $"/templates/{qse}/desenho", new { revisao = 0, documento });
        await Recusado("POST", $"/templates/{qse}/desenho/renderizar", renderizar);
        await Recusado("POST", $"/templates/{id}/desenho/importar-de/{qse}", new { revisao = 1 });

        // Origem sem desenho e sem layout publicado.
        await Recusado("POST", $"/templates/{id}/desenho/importar-de/{deArquivo}", new { revisao = 1 });

        Avaliacoes.TemplateEmUso = true;
        await Recusado("POST", $"/templates/{id}/desenho/renderizar", new { revisao = 1, motivo = "Em uso" });
        // Em uso, o desenho continua editável: é ele que se copia para um template novo.
        await SalvarAsync(http, id, 1, Desenhos.Padrao());
        Avaliacoes.TemplateEmUso = false;

        await http.Enviar("POST", $"/templates/{id}/desenho/renderizar", new { revisao = 2, motivo = "Primeira" }).Json(202);
        await Recusado("POST", $"/templates/{id}/desenho/renderizar", new { revisao = 2, motivo = "De novo" });
    }

    [Fact]
    public async Task Renderizacoes_simultaneas_geram_uma_versao_so()
    {
        await using var fabrica = FabricaSemServidorDeJobs();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarDesenhadoAsync(http);
        await SalvarAsync(http, id, 0, Desenhos.Padrao());

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => http.Enviar(
            "POST", $"/templates/{id}/desenho/renderizar", new { revisao = 1, motivo = "Juntas" })));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Accepted);
        foreach (var recusada in respostas.Where(r => r.StatusCode != HttpStatusCode.Accepted))
        {
            Assert.Equal("estado-invalido", (await Task.FromResult(recusada).Json(409)).Texto("codigo"));
        }

        Assert.Equal(1, (await http.Enviar("GET", $"/templates/{id}/layouts").Json(200)).GetArrayLength());
    }

    [Fact]
    public async Task Operador_so_le_unidade_nao_grava_e_outro_cliente_nao_encontra()
    {
        await using var fabrica = Fabrica();
        var admin = fabrica.Como(M.A1.Admin.Http);
        var operador = fabrica.Como(M.Multi.Http);
        var leitor = fabrica.Como(M.A1.Leitor.Http);
        var restrito = fabrica.Como((await M.CriarContaAsync(M.A1.Admin.Http, M.A1.Dominio, new
        {
            nome = "Gestor de unidade",
            email = $"gestor-unidade-{M.Sufixo}@rede.test",
            perfil = "AdminCliente",
            vinculos = new[] { new { clienteId = M.A1.Id, unidadeId = M.A1.Unidade1 } },
        })).Http);
        var doB = await CriarDesenhadoAsync(fabrica.Como(M.B.Admin.Http));
        var meu = await CriarDesenhadoAsync(admin);
        var documento = Desenhos.Json(Desenhos.Padrao());

        (string Metodo, string Rota, Func<object?> Corpo)[] rotas =
        [
            ("GET", "/desenho", () => null),
            ("PUT", "/desenho", () => new { revisao = 0, documento }),
            ("GET", "/desenho/previa", () => null),
            ("POST", "/desenho/renderizar", () => new { revisao = 0, motivo = "Primeira" }),
            ("POST", $"/desenho/importar-de/{meu}", () => new { revisao = 0 }),
        ];

        foreach (var (metodo, rota, corpo) in rotas)
        {
            await admin.Enviar(metodo, $"/templates/{doB}{rota}", corpo()).Json(404);
            await admin.Enviar(metodo, $"/templates/{Guid.NewGuid()}{rota}", corpo()).Json(404);
            await leitor.Enviar(metodo, $"/templates/{meu}{rota}", corpo()).Json(403);
            if (metodo != "GET")
            {
                await operador.Enviar(metodo, $"/templates/{meu}{rota}", corpo()).Json(403);
                await restrito.Enviar(metodo, $"/templates/{meu}{rota}", corpo()).Json(403);
            }
            else
            {
                using var resposta = await operador.Enviar(metodo, $"/templates/{meu}{rota}");
                Assert.Equal(200, (int)resposta.StatusCode);
            }
        }

        // O template de outro cliente também não serve de origem.
        await admin.Enviar("POST", $"/templates/{meu}/desenho/importar-de/{doB}", new { revisao = 0 }).Json(404);
        var intacto = await fabrica.Como(M.B.Admin.Http).Enviar("GET", $"/templates/{doB}/desenho").Json(200);
        Assert.Equal(0, intacto.Em("revisao").GetInt32());
    }

    [Fact]
    public async Task Importa_o_desenho_de_outro_template_ou_converte_o_layout_publicado()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var desenhado = await CriarDesenhadoAsync(http);
        await SalvarAsync(http, desenhado, 0, Desenhos.Padrao());
        var copia = await CriarDesenhadoAsync(http, 41);

        var copiado = await http
            .Enviar("POST", $"/templates/{copia}/desenho/importar-de/{desenhado}", new { revisao = 0 })
            .Json(200);
        Assert.Equal((1, false), (copiado.Em("revisao").GetInt32(), copiado.Em("importado").GetBoolean()));
        Assert.Equal((desenhado, 40), (copiado.Texto("importadoDe.id"), copiado.Em("importadoDe.codigoQr").GetInt32()));
        Assert.Equal(7, copiado.Em("documento.elementos").GetArrayLength());
        // Alterar a cópia não altera a origem.
        await SalvarAsync(http, copia, 1, Desenhos.Documento(Desenhos.Qr()));
        var original = await http.Enviar("GET", $"/templates/{desenhado}/desenho").Json(200);
        Assert.Equal(7, original.Em("documento.elementos").GetArrayLength());

        // Um template de arquivo com layout publicado vira desenho, inclusive a partir dele mesmo (US4.3).
        var deArquivo = await CriarComLayoutAsync(http);
        await http.Enviar("POST", $"/templates/{deArquivo}/layouts/1/publicar").Json(200);
        await http.Enviar("PUT", $"/templates/{deArquivo}", new
        {
            tipo = "Prova", codigoQr = 32, nome = "Cartão 32", qtdQuestoes = 32, qtdAlternativas = 4,
            origemMaster = "Desenho",
        }).Json(200);

        var convertido = await http
            .Enviar("POST", $"/templates/{deArquivo}/desenho/importar-de/{deArquivo}", new { revisao = 0 })
            .Json(200);

        Assert.True(convertido.Em("importado").GetBoolean());
        var elementos = convertido.Em("documento.elementos").EnumerateArray().ToList();
        var tipos = elementos.Select(e => e.Texto("tipo")).ToList();
        Assert.Contains("GradeDeQuestoes", tipos);
        Assert.Equal(4, tipos.Count(t => t == "CampoAluno"));
        Assert.DoesNotContain("Texto", tipos);
        Assert.DoesNotContain("Logo", tipos);
        var qr = elementos.Single(e => e.Texto("tipo") == "Qr");
        var publicado = await http.Enviar("GET", $"/templates/{deArquivo}/layouts/1").Json(200);
        Assert.Equal(
            (publicado.Em("qr.x").GetInt32(), publicado.Em("qr.largura").GetInt32()),
            (qr.Em("x").GetInt32(), qr.Em("largura").GetInt32()));
        Assert.DoesNotContain("agrupamento", Codigos(convertido));
        // O publicado continua valendo.
        Assert.Equal("Publicada", publicado.Texto("situacao"));
        Assert.Contains("template 32: desenho importado", await AuditoriaAsync(fabrica));
    }

    private async Task<List<string?>> AuditoriaAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> fabrica)
    {
        await using var escopo = fabrica.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var usuario = await db.Usuarios.Where(u => u.PublicId == Guid.Parse(M.A1.Admin.Id)).Select(u => u.Id).SingleAsync(Ct);
        return await db.Auditoria.Where(a => a.UsuarioId == usuario).Select(a => a.Detalhe).ToListAsync(Ct);
    }
}
