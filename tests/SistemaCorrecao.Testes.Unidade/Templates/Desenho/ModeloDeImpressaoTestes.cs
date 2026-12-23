using System.Text;
using NSubstitute;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Application.Services;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>O que a impressão recebe (data-model, "Modelo de impressão").</summary>
public sealed class ModeloDeImpressaoTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly Falsos _falsos = new();

    [Fact]
    public async Task Versao_desenhada_usa_o_master_e_as_posicoes_dela_mesmo_com_outro_master_no_template()
    {
        var template = _falsos.Com(DesenhosDeTeste.Template(), 5);
        template.DefinirMaster("outro/master.png", 2480, 3508, "outro");
        var layout = VersaoLayout.Desenho(5, 3, "Motivo", new Area(100, 100, 540, 540), 1, importado: false);
        layout.ConcluirExtracao(
            new ResumoLayout(2480, 3508, 20, 4, 4, 0, 0, new Area(100, 100, 540, 540)),
            new ArquivosDoLayout("l.json", "ref.png", "h", "m"), template);
        layout.Publicar(Publicavel(template, "m"), DateTime.UtcNow, 1);
        template.DefinirMaster("outro/master.png", 2480, 3508, "outro");
        _falsos.Layouts.ObterPorIdAsync(40, Ct).Returns(layout);
        var pasta = $"clientes/{Falsos.Cliente}/templates/{template.PublicId}/layouts/v3/";
        _falsos.Arquivos.Gravados[pasta + "desenho.json"] =
            Encoding.UTF8.GetBytes(EsquemaDoDesenho.Serializar(DesenhosDeTeste.Padrao()));
        _falsos.Posicoes.ListarAsync(5, Ct).Returns(
            [new PosicaoTemplate(5, new Posicao(CampoDoCartao.Nome, new Area(1, 1, 10, 10), 20))]);

        var modelo = await Porta().ModeloDeCartaoAsync(5, 40, Ct);

        Assert.Equal(pasta + "master.png", modelo.ArquivoMaster);
        Assert.Equal(5, modelo.Posicoes.Count);
        var nome = modelo.Posicoes.Single(p => p.Campo == CampoDoCartao.Nome);
        Assert.Equal((700, 180, 11), (nome.X, nome.Y, nome.TamanhoFonte));
    }

    [Fact]
    public async Task Sem_a_foto_do_desenho_nao_ha_modelo()
    {
        var template = _falsos.Com(DesenhosDeTeste.Template(), 5);
        var layout = VersaoLayout.Desenho(5, 3, "Motivo", new Area(100, 100, 540, 540), 1, importado: false);
        layout.ConcluirExtracao(
            new ResumoLayout(2480, 3508, 20, 4, 4, 0, 0, new Area(100, 100, 540, 540)),
            new ArquivosDoLayout("l.json", "ref.png", "h", "m"), template);
        layout.Publicar(Publicavel(template, "m"), DateTime.UtcNow, 1);
        _falsos.Layouts.ObterPorIdAsync(40, Ct).Returns(layout);

        var erro = await Assert.ThrowsAsync<SistemaCorrecao.Compartilhado.Erros.ErroAplicacaoException>(
            () => Porta().ModeloDeCartaoAsync(5, 40, Ct));

        Assert.Equal("estado-invalido", erro.Codigo);
    }

    private static Template Publicavel(Template template, string hash)
    {
        template.DefinirMaster("v/master.png", 2480, 3508, hash);
        return template;
    }

    private ConsultaTemplates Porta() => new(
        _falsos.Templates, _falsos.Layouts, Substitute.For<ICalibracaoRepositorio>(), _falsos.Posicoes,
        _falsos.Arquivos, _falsos.Clientes);
}
