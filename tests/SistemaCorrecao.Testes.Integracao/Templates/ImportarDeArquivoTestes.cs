using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Application.Services;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>"Editar no sistema" e "partir de outro template" com recuperação (US1, US3.5, US5).</summary>
public sealed class ImportarDeArquivoTestes(ApiFixture api) : TesteDeDesenho(api)
{
    private static object Pedido(int revisao = 0, int? versaoLayout = null, bool? recuperarConteudo = null)
        => new { revisao, versaoLayout, recuperarConteudo };

    private static IEnumerable<string> Tipos(JsonElement resposta)
        => resposta.Em("documento.elementos").EnumerateArray().Select(e => e.Texto("tipo"));

    [Fact]
    public async Task Leva_o_cartao_de_arquivo_ao_editor_com_o_conteudo_e_gera_a_versao()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarAsync(http);
        // O bloco preto é conteúdo que o conversor não conhece.
        await http.Enviar("PUT", $"/templates/{id}/master", Png(MasterMarcado())).Json(200);
        await ExtrairAsync(http, id, "Primeira extração", "Concluido");
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);

        var resposta = await http.Enviar("POST", $"/templates/{id}/desenho/importar-de-arquivo", Pedido()).Json(200);

        Assert.Equal((1, true), (resposta.Em("revisao").GetInt32(), resposta.Em("importado").GetBoolean()));
        Assert.Contains("GradeDeQuestoes", Tipos(resposta));
        Assert.True(resposta.Em("recuperados.imagens").GetInt32() >= 1, resposta.GetRawText());
        var listadas = (await http.Enviar("GET", $"/templates/{id}/desenho/imagens").Json(200)).EnumerateArray().ToList();
        Assert.Equal(resposta.Em("recuperados.imagens").GetInt32(), listadas.Count);
        Assert.All(listadas, i => Assert.True(i.Em("referenciada").GetBoolean()));
        await PngAsync(http, $"/templates/{id}/desenho/imagens/{listadas[0].Texto("imagemId")}");
        var template = await http.Enviar("GET", $"/templates/{id}").Json(200);
        Assert.Equal("Desenho", template.Texto("origemMaster"));
        Assert.Contains(
            "template 32: cartão de arquivo levado ao editor, layout 1", await AuditoriaDoAdminAsync(fabrica));
        // Depois de desenhado, não se importa de arquivo de novo.
        var recusa = await http
            .Enviar("POST", $"/templates/{id}/desenho/importar-de-arquivo", Pedido(1))
            .Json(409);
        Assert.Equal("estado-invalido", recusa.Texto("codigo"));
        // O que a recuperação cria não impede gerar o cartão.
        await RenderizarAsync(http, id, 1);
        var versao = await http.Enviar("GET", $"/templates/{id}/layouts/2").Json(200);
        Assert.Equal("Rascunho", versao.Texto("situacao"));
    }

    [Fact]
    public async Task Master_de_outro_cartao_enviado_depois_da_extracao_traz_so_a_geometria()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);
        await http.Enviar("PUT", $"/templates/{id}/master", Png(MasterDeslocado())).Json(200);

        var resposta = await http.Enviar("POST", $"/templates/{id}/desenho/importar-de-arquivo", Pedido()).Json(200);

        Assert.Contains("master-diferente", Codigos(resposta, "avisos"));
        Assert.Equal(JsonValueKind.Null, resposta.Em("recuperados").ValueKind);
        Assert.DoesNotContain("Imagem", Tipos(resposta));
        Assert.Contains("Linha", Tipos(resposta));
    }

    /// <summary>
    /// O caso do piloto: a carga inicial publica a versão sem <c>MasterHash</c> e o master chega depois.
    /// </summary>
    [Fact]
    public async Task Carga_inicial_com_master_enviado_depois_recupera_o_conteudo()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(await M.AdminEmpresaEmAsync(M.X, M.A1.Id));
        await http.Enviar("POST", "/templates/carga-inicial", new { conjunto = "semed-manaus" }).Json(200);
        var id = (await http.Enviar("GET", "/templates?tamanho=100").Json(200)).Em("itens").EnumerateArray()
            .Single(t => t.Em("codigoQr").GetInt32() == 32).Texto("id");
        await http.Enviar("PUT", $"/templates/{id}/master", Png(MasterMarcado())).Json(200);

        var resposta = await http.Enviar("POST", $"/templates/{id}/desenho/importar-de-arquivo", Pedido()).Json(200);

        Assert.Contains("master-conferido", Codigos(resposta, "avisos"));
        Assert.DoesNotContain("master-diferente", Codigos(resposta, "avisos"));
        Assert.True(resposta.Em("recuperados.imagens").GetInt32() >= 1, resposta.GetRawText());
        Assert.Contains("Imagem", Tipos(resposta));
    }

    /// <summary>O cartão 32 empurrado 60 pontos para a direita: nenhuma bolha fica onde o layout as espera.</summary>
    private static byte[] MasterDeslocado()
    {
        using var imagem = Cv2.ImDecode(Master, ImreadModes.Grayscale);
        using var deslocada = new Mat(imagem.Size(), imagem.Type(), Scalar.White);
        using var origem = new Mat(imagem, new Rect(0, 0, imagem.Width - 60, imagem.Height));
        using var destino = new Mat(deslocada, new Rect(60, 0, imagem.Width - 60, imagem.Height));
        origem.CopyTo(destino);
        Cv2.ImEncode(".png", deslocada, out var png);
        return png;
    }

    [Fact]
    public async Task Recusas_nao_mudam_o_template()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var semMaster = await CriarAsync(http, 33, "Sem master");
        var id = await CriarComLayoutAsync(http);
        var rota = $"/templates/{id}/desenho/importar-de-arquivo";

        async Task Recusado(string onde, object pedido, int status, string codigo)
            => Assert.Equal(codigo, (await http.Enviar("POST", onde, pedido).Json(status)).Texto("codigo"));

        await Recusado($"/templates/{semMaster}/desenho/importar-de-arquivo", Pedido(), 409, "estado-invalido");
        await Recusado(rota, Pedido(3), 409, "conflito");
        await Recusado(rota, Pedido(versaoLayout: 9), 404, "nao-encontrado");
        await http.Enviar("POST", rota, new { }).Json(400);
        Avaliacoes.TemplateEmUso = true;
        await Recusado(rota, Pedido(), 409, "estado-invalido");
        Avaliacoes.TemplateEmUso = false;
        // Sete letras de código não formam linhas completas na versão do txt.
        await using (var escopo = await fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1))
        {
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Set<VersaoLayout>().ExecuteUpdateAsync(s => s.SetProperty(l => l.QtdCodigoDeficiencia, 7), Ct);
        }

        await Recusado(rota, Pedido(), 400, "codigo-deficiencia-invalido");

        var template = await http.Enviar("GET", $"/templates/{id}").Json(200);
        Assert.Equal("Arquivo", template.Texto("origemMaster"));
        Assert.Equal(0, (await http.Enviar("GET", $"/templates/{id}/desenho").Json(200)).Em("revisao").GetInt32());
    }

    [Fact]
    public async Task Importacoes_simultaneas_gravam_uma_vez_so()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => http.Enviar(
            "POST", $"/templates/{id}/desenho/importar-de-arquivo", Pedido())));

        Assert.Single(respostas, r => (int)r.StatusCode == 200);
        Assert.All(respostas, r => Assert.Contains((int)r.StatusCode, new[] { 200, 409, 503 }));
        Assert.Equal(1, (await http.Enviar("GET", $"/templates/{id}/desenho").Json(200)).Em("revisao").GetInt32());
        var imagens = (await http.Enviar("GET", $"/templates/{id}/desenho/imagens").Json(200)).EnumerateArray().ToList();
        Assert.All(imagens, i => Assert.True(i.Em("referenciada").GetBoolean()));
    }

    [Fact]
    public async Task Versao_desenhada_volta_como_estava()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarDesenhadoAsync(http);
        var imagem = Guid.Parse(await EnviarImagemAsync(http, id));
        var documento = Desenhos.Padrao([.. Desenhos.Adornos(), new ElementoImagem("img", 1800, 700, 150, 150, imagem)]);
        await SalvarAsync(http, id, 0, documento);
        await RenderizarAsync(http, id, 1);
        // Mexe no rascunho e devolve o template à origem de arquivo, com um master enviado.
        await SalvarAsync(http, id, 1, Desenhos.Padrao());
        await http.Enviar("PUT", $"/templates/{id}", new
        {
            tipo = "Prova", codigoQr = 40, nome = "Desenhado 40", qtdQuestoes = 20, qtdAlternativas = 4,
            origemMaster = "Arquivo",
        }).Json(200);
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Master)).Json(200);

        var restaurado = await http
            .Enviar("POST", $"/templates/{id}/desenho/importar-de-arquivo", Pedido(2, versaoLayout: 1))
            .Json(200);

        Assert.False(restaurado.Em("importado").GetBoolean());
        Assert.Equal(JsonValueKind.Null, restaurado.Em("recuperados").ValueKind);
        Assert.Equal(
            documento.Elementos.Select(e => e.Id),
            restaurado.Em("documento.elementos").EnumerateArray().Select(e => e.Texto("id")));
        Assert.Empty(restaurado.Em("problemas").EnumerateArray());
    }

    [Fact]
    public async Task Parte_de_outro_template_com_as_imagens_e_recupera_o_conteudo_do_master()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var desenhado = await CriarDesenhadoAsync(http);
        var imagem = Guid.Parse(await EnviarImagemAsync(http, desenhado));
        await SalvarAsync(http, desenhado, 0, Desenhos.Padrao(new ElementoImagem("img", 1800, 700, 150, 150, imagem)));
        var copia = await CriarDesenhadoAsync(http, 41);

        var copiado = await http
            .Enviar("POST", $"/templates/{copia}/desenho/importar-de/{desenhado}", new { revisao = 0 })
            .Json(200);

        Assert.DoesNotContain("imagem-ausente", Codigos(copiado));
        var daCopia = Assert.Single((await http.Enviar("GET", $"/templates/{copia}/desenho/imagens").Json(200)).EnumerateArray());
        Assert.Equal(imagem, daCopia.Em("imagemId").GetGuid());

        var deArquivo = await CriarAsync(http);
        await http.Enviar("PUT", $"/templates/{deArquivo}/master", Png(MasterMarcado())).Json(200);
        await ExtrairAsync(http, deArquivo, "Primeira extração", "Concluido");
        await http.Enviar("POST", $"/templates/{deArquivo}/layouts/1/publicar").Json(200);
        var novo = (await http.Enviar("POST", "/templates", new
        {
            tipo = "Prova", codigoQr = 42, nome = "Do arquivo", qtdQuestoes = 32, qtdAlternativas = 4,
            origemMaster = "Desenho",
        }).Json(201)).Texto("id");

        var convertido = await http
            .Enviar("POST", $"/templates/{novo}/desenho/importar-de/{deArquivo}", new { revisao = 0 })
            .Json(200);

        Assert.True(convertido.Em("recuperados.imagens").GetInt32() >= 1, convertido.GetRawText());
        // Sem recuperar, só a geometria com a estrutura.
        var geometria = await http
            .Enviar("POST", $"/templates/{novo}/desenho/importar-de/{deArquivo}", new { revisao = 1, recuperarConteudo = false })
            .Json(200);
        Assert.Equal(JsonValueKind.Null, geometria.Em("recuperados").ValueKind);
        Assert.DoesNotContain("Imagem", Tipos(geometria));
        // Os recortes do desenho substituído saem com ele.
        Assert.Empty((await http.Enviar("GET", $"/templates/{novo}/desenho/imagens").Json(200)).EnumerateArray());
    }

    [Fact]
    public async Task Conferencia_reprovada_impede_publicar()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarRenderizadoAsync(http);
        // A limpeza sob as bolhas torna a reprovação rara de provocar pelo desenho: o aviso é gravado direto.
        await using (var escopo = await fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1))
        {
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            var layout = await db.Set<VersaoLayout>().SingleAsync(Ct);
            db.Entry(layout).Property(l => l.Avisos).CurrentValue =
                [new AvisoDeLayout("bolha-nao-detectada", "A bolha A da questão 1 não foi detectada.", Bloqueante: true)];
            await db.SaveChangesAsync(Ct);
        }

        var erro = await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(409);
        var versao = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        var resumo = (await http.Enviar("GET", $"/templates/{id}/layouts").Json(200))[0];

        Assert.Equal("conferencia-reprovada", erro.Texto("codigo"));
        Assert.Equal(
            ["A bolha A da questão 1 não foi detectada."],
            erro.Em("errors.avisos").EnumerateArray().Select(a => a.GetString()));
        Assert.True(versao.Em("avisos")[0].Em("bloqueante").GetBoolean());
        Assert.Equal(["bolha-nao-detectada"], resumo.Em("bloqueios").EnumerateArray().Select(b => b.GetString()));
        Assert.Equal("Rascunho", versao.Texto("situacao"));
    }

    /// <summary>Versão sem geometria (em extração ou que falhou), layout ilegível e template sem editor: 409.</summary>
    [Fact]
    public async Task Versao_sem_geometria_layout_ilegivel_e_template_sem_editor_sao_recusados()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);
        var rota = $"/templates/{id}/desenho/importar-de-arquivo";

        async Task Recusado(string onde, object pedido)
            => Assert.Equal("estado-invalido", (await http.Enviar("POST", onde, pedido).Json(409)).Texto("codigo"));

        foreach (var situacao in new[] { SituacaoLayout.Extraindo, SituacaoLayout.Falhou })
        {
            await using var escopo = await fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Set<VersaoLayout>().ExecuteUpdateAsync(s => s.SetProperty(l => l.Situacao, situacao), Ct);
            await Recusado(rota, Pedido(versaoLayout: 1));
            await db.Set<VersaoLayout>()
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Situacao, SituacaoLayout.Rascunho), Ct);
        }

        var arquivo = Path.Combine(
            Api.PastaDeArquivos, "clientes", M.A1.Id, "templates", id, "layouts", "v1", "layout.json");
        var original = await File.ReadAllTextAsync(arquivo, Ct);
        await File.WriteAllTextAsync(arquivo, "{}", Ct);
        await Recusado(rota, Pedido(versaoLayout: 1));
        await File.WriteAllTextAsync(arquivo, original, Ct);

        var discursivo = (await http
            .Enviar("POST", "/templates", Cadastro(50, "Discursiva", tipo: "Discursivo")).Json(201)).Texto("id");
        await Recusado($"/templates/{discursivo}/desenho/importar-de-arquivo", Pedido());

        Assert.Equal("Arquivo", (await http.Enviar("GET", $"/templates/{id}").Json(200)).Texto("origemMaster"));
    }

    [Fact]
    public async Task Com_a_vez_ocupada_responde_503_sem_gravar()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);

        using (fabrica.Services.GetRequiredService<SemaforoDeImportacao>().Reservar())
        {
            var erro = await http
                .Enviar("POST", $"/templates/{id}/desenho/importar-de-arquivo", Pedido()).Json(503);
            Assert.Equal("importacao-em-andamento", erro.Texto("codigo"));
        }

        Assert.Equal(0, (await http.Enviar("GET", $"/templates/{id}/desenho").Json(200)).Em("revisao").GetInt32());
    }

    /// <summary>A gravação é barrada no banco: origem, rascunho, linhas e arquivos de imagem ficam como estavam.</summary>
    [Fact]
    public async Task Falha_ao_salvar_nao_muda_o_template_nem_deixa_imagem()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarAsync(http);
        await http.Enviar("PUT", $"/templates/{id}/master", Png(MasterMarcado())).Json(200);
        await ExtrairAsync(http, id, "Primeira extração", "Concluido");
        await using var escopo = await fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE FUNCTION teste_recusa_desenho() RETURNS trigger LANGUAGE plpgsql
                AS $$ BEGIN RAISE EXCEPTION 'recusado pelo teste'; END $$;
            CREATE TRIGGER teste_recusa_desenho BEFORE INSERT ON template_desenho
                FOR EACH ROW EXECUTE FUNCTION teste_recusa_desenho();
            """,
            Ct);
        try
        {
            await http.Enviar("POST", $"/templates/{id}/desenho/importar-de-arquivo", Pedido()).Json(500);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync(
                "DROP TRIGGER teste_recusa_desenho ON template_desenho; DROP FUNCTION teste_recusa_desenho();", Ct);
        }

        Assert.Equal("Arquivo", (await http.Enviar("GET", $"/templates/{id}").Json(200)).Texto("origemMaster"));
        Assert.Empty(await db.Set<ImagemDeTemplate>().ToListAsync(Ct));
        var pasta = Path.Combine(Api.PastaDeArquivos, "clientes", M.A1.Id, "templates", id, "desenho", "imagens");
        Assert.True(!Directory.Exists(pasta) || Directory.GetFiles(pasta).Length == 0);
    }

    [Fact]
    public async Task Versao_desenhada_com_cadastro_mudado_avisa_do_perfil()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarRenderizadoAsync(http);
        await http.Enviar("PUT", $"/templates/{id}", new
        {
            tipo = "Prova", codigoQr = 40, nome = "Desenhado 40", qtdQuestoes = 20, qtdAlternativas = 4,
            origemMaster = "Arquivo", qtdFlags = 2,
        }).Json(200);
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Master)).Json(200);

        var restaurado = await http
            .Enviar("POST", $"/templates/{id}/desenho/importar-de-arquivo", Pedido(1, versaoLayout: 1))
            .Json(200);

        Assert.Contains("perfil-alterado", Codigos(restaurado, "avisos"));
    }
}
