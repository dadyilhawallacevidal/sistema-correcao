using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OmrEngine.Contracts;
using OmrEngine.Layouts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Testes.Integracao.Templates;

public sealed class LayoutDeTemplatesTestes(ApiFixture api) : TesteDeDesenho(api)
{
    [Fact]
    public async Task Master_e_conferido_pelo_conteudo_e_normalizado_na_largura_2480()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarAsync(http);
        var rota = $"/templates/{id}/master";

        await http.Enviar("GET", rota).Json(404);
        await http.Enviar("PUT", rota, Png(Imagens.Jpeg(2480, 3508))).Json(415);
        await http.Enviar("PUT", rota, Png(Imagens.Png(999, 1400))).Json(400);
        await http.Enviar("PUT", rota, HttpDeTeste.Arquivo(Imagens.Png(1000, 1414), "image/png", "outra")).Json(400);
        await http.Enviar("PUT", rota, Png(new byte[(20 * 1024 * 1024) + 1])).Json(413);

        var enviado = await http.Enviar("PUT", rota, Png(Imagens.Png(1240, 1754))).Json(200);

        Assert.True(enviado.Em("temMaster").GetBoolean());
        Assert.Equal(2480, enviado.Em("largura").GetInt32());
        Assert.Equal(3508, enviado.Em("altura").GetInt32());
        Assert.Equal((2480, 3508), await PngAsync(http, rota));
        Assert.True((await http.Enviar("GET", $"/templates/{id}").Json(200)).Em("temMaster").GetBoolean());
    }

    [Fact]
    public async Task Extrai_publica_e_ativa_o_layout_do_master()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarAsync(http);
        var layouts = $"/templates/{id}/layouts";

        var semMaster = await http.Enviar("POST", layouts, new { motivo = "Primeira extração" }).Json(400);
        Assert.True(semMaster.Em("errors").TryGetProperty("master", out _), semMaster.GetRawText());
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Master)).Json(200);
        await http.Enviar("POST", layouts, new { motivo = "x" }).Json(400);
        await http.Enviar("POST", layouts, new
        {
            motivo = "QR fora", parametros = new { qr = new { x = 2400, y = 0, largura = 540, altura = 540 } },
        }).Json(400);
        await http.Enviar("POST", $"/templates/{id}/ativar").Json(409);

        using (var resposta = await http.Enviar("POST", layouts, new
        {
            motivo = "Primeira extração", parametros = new { minimoAlternativas = 0, minimoLinhasPorColuna = 4 },
        }))
        {
            var corpo = await resposta.Content.ReadAsStringAsync(Ct);
            Assert.True((int)resposta.StatusCode == 202, corpo);
            using var aceita = JsonDocument.Parse(corpo);
            var jobId = aceita.RootElement.Texto("jobId");
            Assert.Equal($"/api/v1/jobs/{jobId}", resposta.Headers.Location!.OriginalString);
            Assert.Equal(1, aceita.RootElement.Em("versao").GetInt32());
            var job = await AteTerminarAsync(http, jobId);
            Assert.True(job.Texto("estado") == "Concluido", job.GetRawText());
            Assert.Equal(id, job.Texto("referencia.id"));
        }

        var lista = await http.Enviar("GET", layouts).Json(200);
        Assert.Equal("Rascunho", lista[0].Texto("situacao"));
        Assert.Equal("Extracao", lista[0].Texto("origem"));
        Assert.True(lista[0].Em("consistente").GetBoolean());

        var layout = await http.Enviar("GET", $"{layouts}/1").Json(200);
        Assert.Equal(Embutido.Questoes.Count, layout.Em("qtdQuestoes").GetInt32());
        Assert.Equal(4, layout.Em("qtdAlternativas").GetInt32());
        Assert.Equal(Embutido.Flags.Count, layout.Em("qtdFlags").GetInt32());
        Assert.Equal(Embutido.CodigoDeficiencia.Count, layout.Em("qtdCodigoDeficiencia").GetInt32());
        Assert.Equal(2480, layout.Em("largura").GetInt32());
        Assert.Equal(540, layout.Em("qr.largura").GetInt32());
        Assert.Empty(layout.Em("divergencias").EnumerateArray());
        await http.Enviar("GET", $"{layouts}/2").Json(404);
        Assert.Equal((1240, 1754), await PngAsync(http, $"{layouts}/1/previa"));

        var publicado = await http.Enviar("POST", $"{layouts}/1/publicar").Json(200);
        Assert.Equal("Publicada", publicado.Texto("situacao"));
        await http.Enviar("POST", $"{layouts}/1/publicar").Json(409);
        Assert.Equal("Ativo", (await http.Enviar("POST", $"/templates/{id}/ativar").Json(200)).Texto("situacao"));
        await http.Enviar("POST", $"/templates/{id}/ativar").Json(409);
        await http.Enviar("POST", $"{layouts}/1/arquivar").Json(409);
        // Publicado uma vez, só o nome muda.
        await http.Enviar("PUT", $"/templates/{id}", Cadastro(99)).Json(409);
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Imagens.Png(1000, 1000))).Json(400);

        // Uma segunda versão publicada arquiva a primeira.
        await ExtrairAsync(http, id, "Revisão do formulário", "Concluido");
        await http.Enviar("POST", $"{layouts}/2/publicar").Json(200);
        var versoes = await http.Enviar("GET", layouts).Json(200);
        Assert.Equal(["Publicada", "Arquivada"], versoes.EnumerateArray().Select(v => v.Texto("situacao")));
        Assert.Equal(2, (await http.Enviar("GET", $"/templates/{id}").Json(200)).Em("layoutPublicado.versao").GetInt32());
        var naLista = await http.Enviar("GET", "/templates?situacao=Ativo").Json(200);
        Assert.Equal(2, naLista.Em("itens")[0].Em("versaoLayoutPublicada").GetInt32());

        var arquivado = await http.Enviar("POST", $"/templates/{id}/arquivar").Json(200);
        Assert.Equal("Arquivado", arquivado.Texto("situacao"));
        await http.Enviar("POST", $"/templates/{id}/arquivar").Json(409);
        Assert.Equal("Arquivada", (await http.Enviar("POST", $"{layouts}/2/arquivar").Json(200)).Texto("situacao"));
        await http.Enviar("POST", $"{layouts}/2/arquivar").Json(409);
    }

    [Fact]
    public async Task Trocar_o_master_arquiva_os_rascunhos_do_master_anterior()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);
        var layouts = $"/templates/{id}/layouts";

        // O mesmo arquivo não muda nada.
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Master)).Json(200);
        Assert.Equal("Rascunho", (await http.Enviar("GET", $"{layouts}/1").Json(200)).Texto("situacao"));

        await http.Enviar("PUT", $"/templates/{id}/master", Png(Imagens.Png(2480, 3508))).Json(200);

        Assert.Equal("Arquivada", (await http.Enviar("GET", $"{layouts}/1").Json(200)).Texto("situacao"));
        await http.Enviar("POST", $"{layouts}/1/publicar").Json(409);
        await using var escopo = fabrica.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var usuario = await db.Usuarios.Where(u => u.PublicId == Guid.Parse(M.A1.Admin.Id)).Select(u => u.Id).SingleAsync(Ct);
        Assert.Contains(
            "template 32: layout 1 arquivado (master trocado)",
            await db.Auditoria.Where(a => a.UsuarioId == usuario).Select(a => a.Detalhe).ToListAsync(Ct));
    }

    [Fact]
    public async Task Master_reenviado_aparece_na_previa_da_versao_publicada()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);
        var previa = $"/templates/{id}/layouts/1/previa";
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);
        Assert.False(await TemMarcaAsync(http, previa));

        await http.Enviar("PUT", $"/templates/{id}/master", Png(MasterMarcado())).Json(200);

        Assert.True(await TemMarcaAsync(http, previa));
    }

    [Fact]
    public async Task Rascunho_extraido_de_outro_master_nao_e_publicado()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);
        // Como se o master tivesse mudado enquanto a extração rodava.
        await using (var escopo = await fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1))
        {
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.Set<VersaoLayout>().ExecuteUpdateAsync(
                s => s.SetProperty(l => l.MasterHash, new string('0', 64)), Ct));
        }

        var erro = await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(409);

        Assert.Equal(("estado-invalido", "O master mudou depois desta extração."), (erro.Texto("codigo"), erro.Texto("title")));
    }

    [Fact]
    public async Task Porta_e_repositorio_do_motor_entregam_o_layout_publicado_so_ao_dono()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);
        var repositorio = fabrica.Services.GetRequiredService<ILayoutRepository>();

        LayoutRef referencia;
        await using (var escopo = await fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1))
        {
            var porta = escopo.ServiceProvider.GetRequiredService<IConsultaTemplates>();
            var template = await porta.TemplatePorCodigoQrAsync(32, Ct);
            Assert.NotNull(template);
            Assert.Equal(Guid.Parse(id), template.PublicId);
            Assert.Equal(template, await porta.TemplateAsync(template.PublicId, Ct));
            Assert.Equal(template, await porta.TemplatePorIdAsync(template.Id, Ct));
            Assert.Equal("1.2", template.VersaoTxt);
            Assert.True(template.TemMaster);

            referencia = (await porta.LayoutAsync(template.LayoutPublicadoId!.Value, Ct))!;
            Assert.Equal(1, referencia.Versao);
            var modelo = await porta.ModeloDeCartaoAsync(template.Id, referencia.Id, Ct);
            Assert.EndsWith("master.png", modelo.ArquivoMaster, StringComparison.Ordinal);
            Assert.Equal(5, modelo.Posicoes.Count);
            Assert.Equal(0, modelo.Posicoes.Single(p => p.Campo == CampoDoCartao.Qr).TamanhoFonte);
            var calibracao = await porta.CalibracaoAtualAsync(template.Id, Ct);
            Assert.Equal((null, 0), (calibracao.Id, calibracao.Versao));
        }

        await using (var alheio = await fabrica.EscopoDoClienteAsync(M.B.Admin, M.B))
        {
            var porta = alheio.ServiceProvider.GetRequiredService<IConsultaTemplates>();
            Assert.Null(await porta.TemplateAsync(Guid.Parse(id), Ct));
            Assert.Null(await porta.TemplatePorCodigoQrAsync(32, Ct));
            Assert.Null(await porta.LayoutAsync(referencia.Id, Ct));
            await Assert.ThrowsAsync<ErroAplicacaoException>(
                () => porta.ModeloDeCartaoAsync(referencia.TemplateId, referencia.Id, Ct));
        }

        // A chave traz o tenant: o repositório funciona fora de qualquer requisição.
        var carregado = repositorio.Carregar(referencia.Chave);
        Assert.Same(carregado, repositorio.Carregar(referencia.Chave));
        Assert.NotNull(carregado.ReferenciaPng);
        Assert.Equal("32", carregado.Id);
        Assert.Equal(Embutido.Questoes.Count, carregado.Questoes.Count);
        foreach (var (esperada, extraida) in Embutido.Questoes.Zip(carregado.Questoes))
        {
            Assert.Equal(esperada.Numero, extraida.Numero);
            Assert.Equal(esperada.Alternativas.Select(a => a.Letra), extraida.Alternativas.Select(a => a.Letra));
            foreach (var (a, b) in esperada.Alternativas.Zip(extraida.Alternativas))
            {
                Assert.True(Math.Abs(a.X - b.X) <= 3 && Math.Abs(a.Y - b.Y) <= 3, $"Q{esperada.Numero}: {a} x {b}");
            }
        }

        var outroCliente = $"{Guid.Parse(M.B.Id):N}/{referencia.Chave.Split('/')[1]}";
        Assert.Throws<KeyNotFoundException>(() => repositorio.Carregar(outroCliente));
        Assert.Throws<KeyNotFoundException>(() => repositorio.Carregar($"{Guid.NewGuid():N}/{Guid.NewGuid():N}"));
        Assert.Throws<KeyNotFoundException>(() => repositorio.Carregar("semed-manaus/32"));
    }

    [Fact]
    public async Task Imagem_que_nao_e_um_cartao_deixa_a_versao_em_falha()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarAsync(http);
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Imagens.Png(1000, 1414))).Json(200);

        var job = await ExtrairAsync(http, id, "Página em branco", "Falhou");

        Assert.False(string.IsNullOrWhiteSpace(job.Texto("erro")));
        var layout = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.Equal("Falhou", layout.Texto("situacao"));
        Assert.False(layout.Em("consistente").GetBoolean());
        await http.Enviar("GET", $"/templates/{id}/layouts/1/previa").Json(409);
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(409);
    }

    [Fact]
    public async Task Layout_que_diverge_do_cadastro_nao_e_publicado_ate_o_cadastro_bater()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = (await http.Enviar("POST", "/templates", Cadastro(32, "Cartão errado", 44)).Json(201)).Texto("id");
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Master)).Json(200);
        await ExtrairAsync(http, id, "Cadastro errado", "Concluido");

        var layout = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.False(layout.Em("consistente").GetBoolean());
        Assert.NotEmpty(layout.Em("divergencias").EnumerateArray());
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(409);

        await http.Enviar("PUT", $"/templates/{id}", Cadastro(32, "Cartão certo", 32)).Json(200);
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);
    }

    [Fact]
    public async Task Extracao_obedece_as_quantidades_do_cadastro()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        // Um cartão com 2 flags e sem código, desenhado no sistema, faz o papel do arquivo enviado.
        object Cartao(int codigoQr, string origemMaster) => new
        {
            tipo = "Prova", codigoQr, nome = $"Duas flags {codigoQr}", qtdQuestoes = 20, qtdAlternativas = 4,
            origemMaster, qtdFlags = 2, qtdCodigoDeficiencia = 0,
        };
        var desenhado = (await http.Enviar("POST", "/templates", Cartao(40, "Desenho")).Json(201)).Texto("id");
        var quadro = Desenhos.Flags() with { Itens = [.. Desenhos.Flags().Itens.Take(2)] };
        await SalvarAsync(
            http, desenhado, 0, Desenhos.Documento(
                [Desenhos.Qr(), .. Desenhos.Campos(), Desenhos.Grade(), quadro, .. Desenhos.Adornos()]));
        await RenderizarAsync(http, desenhado, 1);
        await http.Enviar("POST", $"/templates/{desenhado}/layouts/1/publicar").Json(200);
        using var download = await http.Enviar("GET", $"/templates/{desenhado}/master");
        var master = await download.Content.ReadAsByteArrayAsync(Ct);

        var id = (await http.Enviar("POST", "/templates", Cartao(41, "Arquivo")).Json(201)).Texto("id");
        await http.Enviar("PUT", $"/templates/{id}/master", Png(master)).Json(200);
        await ExtrairAsync(http, id, "Duas flags", "Concluido");

        var layout = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.Equal((2, 0), (layout.Em("qtdFlags").GetInt32(), layout.Em("qtdCodigoDeficiencia").GetInt32()));
        Assert.True(layout.Em("consistente").GetBoolean(), layout.GetRawText());
        var extraido = TemplateLayoutJson.Desserializar(await File.ReadAllTextAsync(
            Path.Combine(Api.PastaDeArquivos, "clientes", M.A1.Id, "templates", id, "layouts", "v1", "layout.json"), Ct));
        Assert.Equal(["ausente", "deficiente"], extraido.Flags.Keys.Order());
    }

    [Fact]
    public async Task Layout_com_quantidade_diferente_da_informada_nao_e_publicado()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);

        await http.Enviar("PUT", $"/templates/{id}", new
        {
            tipo = "Prova", codigoQr = 32, nome = "Cartão 32", qtdQuestoes = 32, qtdAlternativas = 4, qtdFlags = 1,
        }).Json(200);

        var layout = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.False(layout.Em("consistente").GetBoolean());
        Assert.NotEmpty(layout.Em("divergencias").EnumerateArray());
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(409);
    }

    [Fact]
    public async Task Template_desenhado_nao_recebe_master_extracao_nem_posicoes()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarDesenhadoAsync(http);

        foreach (var (metodo, rota, corpo) in new (string, string, object)[]
        {
            ("PUT", "master", Png(Master)),
            ("POST", "layouts", new { motivo = "Extrair de arquivo" }),
            ("PUT", "posicoes", new { posicoes = Array.Empty<object>() }),
        })
        {
            var erro = await http.Enviar(metodo, $"/templates/{id}/{rota}", corpo).Json(409);
            Assert.Equal("O cartão deste template é desenhado no sistema.", erro.Texto("title"));
        }
    }
}
