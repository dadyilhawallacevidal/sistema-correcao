using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>Geração da versão desenhada pelo job e a publicação dela.</summary>
public sealed class DesenhoJobEPublicacaoTestes(ApiFixture api) : TesteDeDesenho(api)
{
    [Fact]
    public async Task Gera_publica_e_promove_o_master_e_as_posicoes()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarDesenhadoAsync(http);
        await SalvarAsync(http, id, 0, Desenhos.Padrao(Desenhos.Adornos()));

        var jobId = await RenderizarAsync(http, id, 1);

        var job = await http.Enviar("GET", $"/jobs/{jobId}").Json(200);
        Assert.Equal(("RenderizarDesenho", id), (job.Texto("tipo"), job.Texto("referencia.id")));
        Assert.Equal((3, 3), (job.Em("total").GetInt32(), job.Em("processados").GetInt32()));
        var versao = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.Equal(("Desenho", "Rascunho"), (versao.Texto("origem"), versao.Texto("situacao")));
        Assert.True(versao.Em("consistente").GetBoolean(), versao.GetRawText());
        Assert.False(versao.Em("importado").GetBoolean());
        Assert.Equal((20, 4, 4, 0), (
            versao.Em("qtdQuestoes").GetInt32(), versao.Em("qtdAlternativas").GetInt32(),
            versao.Em("qtdFlags").GetInt32(), versao.Em("qtdCodigoDeficiencia").GetInt32()));
        Assert.Empty(Codigos(versao, "avisos"));
        Assert.Equal(5, versao.Em("posicoes").GetArrayLength());
        Assert.Equal((1240, 1754), await PngAsync(http, $"/templates/{id}/layouts/1/previa"));
        var antes = await http.Enviar("GET", $"/templates/{id}").Json(200);
        Assert.False(antes.Em("temMaster").GetBoolean());

        // O desenho editado depois não impede publicar a foto (caso de borda).
        await SalvarAsync(http, id, 1, Desenhos.Documento(Desenhos.Qr()));
        var publicada = await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);

        Assert.Equal("Publicada", publicada.Texto("situacao"));
        var depois = await http.Enviar("GET", $"/templates/{id}").Json(200);
        Assert.True(depois.Em("temMaster").GetBoolean());
        Assert.Equal((2480, 3508), await PngAsync(http, $"/templates/{id}/master"));
        var nome = depois.Em("posicoes").EnumerateArray().Single(p => p.Texto("campo") == "Nome");
        Assert.Equal((700, 180), (nome.Em("x").GetInt32(), nome.Em("y").GetInt32()));
        await http.Enviar("POST", $"/templates/{id}/ativar").Json(200);
    }

    [Fact]
    public async Task Cartao_sem_estrutura_fica_em_rascunho_e_nao_publica()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarDesenhadoAsync(http);
        await SalvarAsync(http, id, 0, Desenhos.Padrao());
        await RenderizarAsync(http, id, 1);

        var versao = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        var recusa = await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(409);

        Assert.Equal(["alinhamento-fraco"], Codigos(versao, "avisos"));
        Assert.Equal("alinhamento-fraco", recusa.Texto("codigo"));
        var depois = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.Equal("Rascunho", depois.Texto("situacao"));
        var template = await http.Enviar("GET", $"/templates/{id}").Json(200);
        Assert.False(template.Em("temMaster").GetBoolean());
    }

    [Fact]
    public async Task Publicacao_e_recusada_com_uso_origem_trocada_ou_cadastro_alterado()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarRenderizadoAsync(http);
        var publicar = $"/templates/{id}/layouts/1/publicar";

        object Alterado(string origem = "Desenho", int questoes = 20, int? qtdFlags = null) => new
        {
            tipo = "Prova", codigoQr = 40, nome = "Desenhado 40", qtdQuestoes = questoes, qtdAlternativas = 4,
            origemMaster = origem, qtdFlags,
        };

        Avaliacoes.TemplateEmUso = true;
        await http.Enviar("POST", publicar).Json(409);
        Avaliacoes.TemplateEmUso = false;

        await http.Enviar("PUT", $"/templates/{id}", Alterado(origem: "Arquivo")).Json(200);
        await http.Enviar("POST", publicar).Json(409);

        await http.Enviar("PUT", $"/templates/{id}", Alterado(questoes: 21)).Json(200);
        await http.Enviar("POST", publicar).Json(409);

        await http.Enviar("PUT", $"/templates/{id}", Alterado(qtdFlags: 2)).Json(200);
        await http.Enviar("POST", publicar).Json(409);

        await http.Enviar("PUT", $"/templates/{id}", Alterado()).Json(200);
        await http.Enviar("POST", publicar).Json(200);
    }

    [Fact]
    public async Task Geracao_que_falha_deixa_a_versao_como_falha_e_e_reprocessada()
    {
        var desenhista = new DesenhistaQueFalhaUmaVez();
        await using var fabrica = Fabrica().WithWebHostBuilder(
            b => b.ConfigureTestServices(s => s.AddSingleton<IDesenhistaDeMaster>(desenhista)));
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarDesenhadoAsync(http);
        await SalvarAsync(http, id, 0, Desenhos.Padrao());

        var jobId = await RenderizarAsync(http, id, 1, "Falhou");

        var falha = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.Equal("Falhou", falha.Texto("situacao"));
        Assert.Equal(DesenhistaQueFalhaUmaVez.Mensagem, falha.Em("divergencias")[0].GetString());
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(409);

        var reprocessado = await http.Enviar("POST", $"/jobs/{jobId}/reprocessar").Json(202);
        var job = await AteTerminarAsync(http, reprocessado.Texto("jobId"));

        Assert.True(job.Texto("estado") == "Concluido", job.GetRawText());
        var refeita = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.Equal("Rascunho", refeita.Texto("situacao"));
        Assert.Empty(refeita.Em("divergencias").EnumerateArray());
    }

    /// <summary>Falha de vez na primeira geração do master (a prévia do editor usa outra largura).</summary>
    private sealed class DesenhistaQueFalhaUmaVez : IDesenhistaDeMaster
    {
        public const string Mensagem = "Não foi possível desenhar o cartão.";

        private readonly DesenhistaDeMaster _real = new();
        private int _geracoes;

        public MasterDesenhado Desenhar(
            DocumentoDesenho documento,
            PerfilDeVersao perfil,
            LogosDoDesenho logos,
            int largura = RegrasTemplate.LarguraNormalizada)
            => largura == RegrasTemplate.LarguraNormalizada && Interlocked.Increment(ref _geracoes) == 1
                ? throw new FalhaPermanenteException(Mensagem)
                : _real.Desenhar(documento, perfil, logos, largura);

        public IReadOnlyDictionary<string, IReadOnlyList<Area>> MedirTextos(
            DocumentoDesenho documento, LogosDoDesenho? logos = null)
            => _real.MedirTextos(documento, logos);
    }
}
