using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Leitura.Application;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class PaginaRecusadaTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Pagina_recusada_deixa_o_lote_com_pendencias_e_o_reprocesso_a_recupera()
    {
        var defeito = new Defeito { Pagina = 2 };
        await using var cenario = await Cenario.CriarAsync(Api, M, s =>
        {
            var real = s.Last(d => d.ServiceType == typeof(IImagensDeCartao)).ImplementationType!;
            s.AddSingleton<IImagensDeCartao>(p => new ImagensComDefeito(
                (IImagensDeCartao)ActivatorUtilities.CreateInstance(p, real), defeito));
        });

        var (lote, cartoes) = await cenario.LoteLidoAsync(
            new Pagina(Cenario.Qr(Cenario.Ana)),
            new Pagina(Cenario.Qr(Cenario.Carla)),
            new Pagina(Cenario.Qr(Cenario.Bruno, turma: 13)));

        Assert.Equal(2, cartoes.Count);
        var detalhe = await cenario.Operador.Enviar("GET", $"/lotes/{lote}").Json(200);
        Assert.Equal(("ConcluidoComPendencias", 3), (detalhe.Texto("estado"), detalhe.GetProperty("totalPaginas").GetInt32()));
        var arquivo = detalhe.GetProperty("arquivos")[0];
        Assert.False(arquivo.GetProperty("aceito").GetBoolean());
        Assert.Contains(": 2.", arquivo.Texto("motivo"), StringComparison.Ordinal);
        var pendentes = await cenario.Operador.Enviar("GET", "/lotes?estado=ConcluidoComPendencias").Json(200);
        Assert.Equal([lote], pendentes.Ids());
        Assert.Empty((await cenario.Operador.Enviar("GET", "/lotes?estado=Concluido").Json(200)).Ids());

        // Nenhum cartão em Erro: o que há para reprocessar é a página.
        defeito.Pagina = 0;
        var reprocessado = await cenario.Operador
            .Enviar("POST", $"/lotes/{lote}/reprocessar", new { apenas = new[] { "Erro" }, motivo = "Tentar a página." })
            .Json(202);
        await cenario.AguardarJobAsync(reprocessado.Texto("jobId"));

        detalhe = await cenario.Operador.Enviar("GET", $"/lotes/{lote}").Json(200);
        Assert.Equal(("Concluido", 3), (detalhe.Texto("estado"), detalhe.Em("contadores.lido").GetInt32()));
        Assert.True(detalhe.GetProperty("arquivos")[0].GetProperty("aceito").GetBoolean());
    }

    /// <summary>A infraestrutura de verdade devolve nula a página que o PDFium não renderiza.</summary>
    [Fact]
    public async Task Renderizacao_entrega_as_paginas_seguintes_a_uma_que_falha()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var imagens = cenario.Fabrica.Services.GetRequiredService<IImagensDeCartao>();

        var paginas = imagens.Paginas(PdfComPaginaQuebrada()).ToList();

        Assert.Equal([true, false, true], paginas.Select(p => p is not null));
    }

    /// <summary>Três páginas na árvore, a do meio apontando para um objeto que não existe.</summary>
    private static byte[] PdfComPaginaQuebrada() => System.Text.Encoding.ASCII.GetBytes("""
        %PDF-1.4
        1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj
        2 0 obj << /Type /Pages /Kids [3 0 R 9 0 R 4 0 R] /Count 3 >> endobj
        3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >> endobj
        4 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >> endobj
        trailer << /Root 1 0 R >>
        %%EOF
        """);

    private sealed class Defeito
    {
        public int Pagina { get; set; }
    }

    private sealed class ImagensComDefeito(IImagensDeCartao real, Defeito defeito) : IImagensDeCartao
    {
        public DocumentoPdf? Inspecionar(Stream pdf) => real.Inspecionar(pdf);

        public IEnumerable<byte[]?> Paginas(byte[] pdf)
            => real.Paginas(pdf).Select((png, i) => i + 1 == defeito.Pagina ? null : png);

        public string? LerQr(byte[] png) => real.LerQr(png);

        public byte[] Recortar(byte[] png, Regiao regiao, int ampliacao) => real.Recortar(png, regiao, ampliacao);
    }
}
