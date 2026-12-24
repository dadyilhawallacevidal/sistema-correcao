using System.Text;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Jobs;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class RenderizarDesenhoJobTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly Falsos _falsos = new();
    private readonly IDesenhistaDeMaster _desenhista = Substitute.For<IDesenhistaDeMaster>();
    private readonly IMotorDeDesenho _motor = Substitute.For<IMotorDeDesenho>();
    private readonly IMotorDeLayout _motorDeLayout = Substitute.For<IMotorDeLayout>();
    private readonly IContextoJob _contexto = Substitute.For<IContextoJob>();
    private readonly Template _template;
    private readonly VersaoLayout _layout;
    private readonly DocumentoDesenho _documento =
        DesenhosDeTeste.Padrao(new ElementoLogo("logo", 1800, 700, 300, 300, DonoDoLogo.Empresa));
    private readonly string _pasta;

    public RenderizarDesenhoJobTestes()
    {
        _template = _falsos.Com(DesenhosDeTeste.Template(), 5);
        _layout = VersaoLayout.Desenho(5, 2, "Motivo", new Area(100, 100, 540, 540), 1, importado: true);
        _falsos.Layouts.ObterPorPublicIdAsync(_layout.PublicId, Ct).Returns(_layout);
        _pasta = $"clientes/{Falsos.Cliente}/templates/{_template.PublicId}/layouts/v2/";
        _falsos.Arquivos.Gravados[_pasta + "desenho.json"] = Encoding.UTF8.GetBytes(EsquemaDoDesenho.Serializar(_documento));
        _falsos.Arquivos.Gravados[_pasta + "perfil.json"] =
            DesenhoDaVersaoHelper.SerializarPerfil(_template.PerfilEfetivo());
        _falsos.Arquivos.Gravados[_pasta + "logo-empresa.jpg"] = [5];
        _desenhista.Desenhar(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(new MasterDesenhado([1], 2480, 3508, [new AvisoDeLayout("texto-cortado", "Cortado.")]));
        _desenhista.MedirTextos(default!, default, default).ReturnsForAnyArgs(new Dictionary<string, IReadOnlyList<Area>>());
        _motor.SerializarLayout(default!, default!, default!).ReturnsForAnyArgs("{\"json\":1}");
        _motor.GerarReferencia(default!).ReturnsForAnyArgs([2]);
        _motor.DetectarBolhas(default!).ReturnsForAnyArgs([]);
        _motor.ContarQuestoes(default!, default, default).ReturnsForAnyArgs(20);
        _motorDeLayout.Previa(default!, default!).ReturnsForAnyArgs([3]);
    }

    private RenderizarDesenhoJob Job => new(
        _falsos.Templates, _falsos.Layouts, _falsos.Clientes, _falsos.Arquivos, _desenhista, _motor, _motorDeLayout,
        _falsos.Unidade);

    [Fact]
    public async Task Gera_os_arquivos_da_versao_e_a_conclui_com_os_avisos()
    {
        await Executar();

        Assert.Equal(SituacaoLayout.Rascunho, _layout.Situacao);
        Assert.True(_layout.Consistente);
        Assert.Equal((20, 4, 4, 0), (_layout.QtdQuestoes, _layout.QtdAlternativas, _layout.QtdFlags, _layout.QtdCodigoDeficiencia));
        Assert.Equal(_pasta + "layout.json", _layout.ArquivoLayout);
        Assert.Equal(_pasta + "ref.png", _layout.ArquivoReferencia);
        Assert.Equal("texto-cortado", _layout.Avisos[0].Codigo);
        // A detecção falsa não achou nada: a conferência avisa, sem bloquear.
        Assert.Contains(_layout.Avisos, a => a.Codigo == "bolha-nao-detectada");
        foreach (var arquivo in new[] { "master.png", "ref.png", "layout.json", "previa.png" })
        {
            Assert.Contains(_pasta + arquivo, _falsos.Arquivos.Gravados.Keys);
        }

        // O logo vem da foto, com o tipo da extensão.
        _desenhista.Received(1).Desenhar(
            Arg.Any<DocumentoDesenho>(), Arg.Any<PerfilDeVersao>(),
            Arg.Is<LogosDoDesenho>(l => l.Empresa!.Tipo == "image/jpeg" && l.Cliente == null), 2480,
            Arg.Any<ImagensDoDesenho>());
        _motor.Received(1).SerializarLayout("7", "1.2", Arg.Is<GeometriaGerada>(g => g.Questoes.Count == 20));
        await _contexto.Received(1).DefinirTotalAsync(3, Ct);
        await _contexto.Received(3).AvancarAsync(1, 0, Ct);
    }

    [Fact]
    public async Task Repetir_depois_de_concluida_nao_faz_nada()
    {
        await Executar();
        _desenhista.ClearReceivedCalls();
        var gravados = _falsos.Arquivos.Gravados.Count;

        await Executar();

        _desenhista.DidNotReceiveWithAnyArgs().Desenhar(default!, default!, default!, default, default);
        Assert.Equal(gravados, _falsos.Arquivos.Gravados.Count);
    }

    [Fact]
    public async Task Cadastro_mudado_depois_do_pedido_nao_entra_no_cartao_e_impede_publicar()
    {
        _template.ConfigurarCartao(OrigemDoMaster.Desenho, qtdFlags: 4, qtdCodigoDeficiencia: 10, emUso: false);

        await Executar();

        // O cartão sai com o perfil que passou nas regras ao renderizar: nenhuma bolha nova sem conferência.
        _desenhista.Received(1).Desenhar(
            Arg.Any<DocumentoDesenho>(), Arg.Is<PerfilDeVersao>(p => p.LetrasCodigo == string.Empty),
            Arg.Any<LogosDoDesenho>(), 2480, Arg.Any<ImagensDoDesenho>());
        Assert.Equal((SituacaoLayout.Rascunho, 0, false), (_layout.Situacao, _layout.QtdCodigoDeficiencia, _layout.Consistente));
        Assert.Throws<ErroAplicacaoException>(() => _layout.Publicar(_template, DateTime.UtcNow, 9));
    }

    [Fact]
    public async Task Versao_que_falhou_e_refeita()
    {
        _layout.Falhar("Antes.");

        await Executar();

        Assert.Equal(SituacaoLayout.Rascunho, _layout.Situacao);
        Assert.Null(_layout.MensagemDeErro);
    }

    [Theory]
    [InlineData("desenho.json")]
    [InlineData("perfil.json")]
    [InlineData("logo-empresa.jpg")]
    public async Task Sem_a_foto_a_versao_falha_com_a_mensagem(string arquivo)
    {
        _falsos.Arquivos.Gravados.Remove(_pasta + arquivo);

        var erro = await Assert.ThrowsAsync<FalhaPermanenteException>(Executar);

        Assert.Equal(SituacaoLayout.Falhou, _layout.Situacao);
        Assert.Equal(erro.Message, _layout.MensagemDeErro);
    }

    [Fact]
    public async Task Falha_transitoria_sobe_e_ao_falhar_de_vez_marca_a_versao()
    {
        _motor.GerarReferencia(default!).ThrowsForAnyArgs(new IOException("disco"));

        await Assert.ThrowsAsync<IOException>(Executar);
        Assert.Equal(SituacaoLayout.Extraindo, _layout.Situacao);
        await Job.AoFalharAsync(new(_layout.PublicId), _contexto, Ct);
        await Job.AoFalharAsync(new(_layout.PublicId), _contexto, Ct);

        Assert.Equal(SituacaoLayout.Falhou, _layout.Situacao);
    }

    [Fact]
    public async Task Versao_inexistente_e_falha_permanente()
        => await Assert.ThrowsAsync<FalhaPermanenteException>(
            () => Job.ExecutarAsync(new(Guid.NewGuid()), _contexto, Ct));

    [Fact]
    public async Task Imagens_vem_da_foto_da_versao_e_nao_do_repositorio()
    {
        var imagem = Guid.NewGuid();
        Gravar(DesenhosDeTeste.Padrao(new ElementoImagem("img", 1800, 700, 100, 100, imagem)));
        _falsos.Arquivos.Gravados[$"{_pasta}img-{imagem:N}.png"] = SistemaCorrecao.Testes.Unidade.Apoio.Imagens.Png(8, 8);

        await Executar();

        _desenhista.Received(1).Desenhar(
            Arg.Any<DocumentoDesenho>(), Arg.Any<PerfilDeVersao>(), Arg.Any<LogosDoDesenho>(), 2480,
            Arg.Is<ImagensDoDesenho>(i => i.De(imagem)!.Largura == 8));
    }

    [Fact]
    public async Task Sem_a_foto_da_imagem_a_versao_falha()
    {
        Gravar(DesenhosDeTeste.Padrao(new ElementoImagem("img", 1800, 700, 100, 100, Guid.NewGuid())));

        await Assert.ThrowsAsync<FalhaPermanenteException>(Executar);

        Assert.Equal(SituacaoLayout.Falhou, _layout.Situacao);
    }

    private void Gravar(DocumentoDesenho documento)
    {
        _falsos.Arquivos.Gravados.Remove(_pasta + "logo-empresa.jpg");
        _falsos.Arquivos.Gravados[_pasta + "desenho.json"] = Encoding.UTF8.GetBytes(EsquemaDoDesenho.Serializar(documento));
    }

    private Task Executar() => Job.ExecutarAsync(new RenderizarDesenhoParametros(_layout.PublicId), _contexto, Ct);
}
