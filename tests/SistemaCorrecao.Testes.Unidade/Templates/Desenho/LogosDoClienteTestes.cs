using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Contratos;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Testes.Unidade.Apoio;
using SistemaCorrecao.Templates.Infra.Desenho;
using SistemaCorrecao.Tenancy.Contracts;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class LogosDoClienteTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly Guid Empresa = Guid.NewGuid();

    private readonly IClienteAtual _clienteAtual = Substitute.For<IClienteAtual>();
    private readonly IClienteService _clientes = Substitute.For<IClienteService>();
    private readonly ILogoService _logos = Substitute.For<ILogoService>();

    public LogosDoClienteTestes()
    {
        var tema = new TemaResponse("#000000", "#ffffff");
        _clienteAtual.ObterAsync(Ct).Returns(new ClienteAtivo(Falsos.Cliente, "cliente"));
        _clientes.ObterAsync(Falsos.Cliente, Ct).Returns(new ClienteResponse(
            Falsos.Cliente, Empresa, "Cliente", "cliente", null, tema, tema, null, true, DateTime.UtcNow, DateTime.UtcNow));
    }

    private LogosDoCliente Porta => new(_clienteAtual, _clientes, _logos);

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    public async Task Entrega_o_logo_do_cliente_e_o_da_empresa_dele(string tipo)
    {
        var (doCliente, daEmpresa) = (Imagens.Png(2, 2), Imagens.Png(3, 3));
        _logos.ObterAsync(DonoDaLogo.Cliente, Falsos.Cliente, Ct).Returns(new LogoArquivo(doCliente, tipo, "a"));
        _logos.ObterAsync(DonoDaLogo.Empresa, Empresa, Ct).Returns(new LogoArquivo(daEmpresa, tipo, "b"));

        var cliente = await Porta.ObterAsync(DonoDoLogo.Cliente, Ct);
        var empresa = await Porta.ObterAsync(DonoDoLogo.Empresa, Ct);

        Assert.Equal((doCliente, tipo), (cliente!.Conteudo, cliente.Tipo));
        Assert.Equal((daEmpresa, tipo), (empresa!.Conteudo, empresa.Tipo));
    }

    [Fact]
    public async Task Imagem_ilegivel_ou_grande_demais_e_indisponivel()
    {
        _logos.ObterAsync(DonoDaLogo.Cliente, Falsos.Cliente, Ct)
            .Returns(new LogoArquivo([1, 2, 3], "image/png", "a"));
        _logos.ObterAsync(DonoDaLogo.Empresa, Empresa, Ct)
            .Returns(new LogoArquivo(Imagens.Png(LogoHelper.LadoMaximo + 1, 1), "image/png", "b"));

        Assert.Null(await Porta.ObterAsync(DonoDoLogo.Cliente, Ct));
        Assert.Null(await Porta.ObterAsync(DonoDoLogo.Empresa, Ct));
    }

    [Fact]
    public async Task Svg_e_ausente_sao_indisponiveis()
    {
        _logos.ObterAsync(DonoDaLogo.Cliente, Falsos.Cliente, Ct).Returns(new LogoArquivo([1], "image/svg+xml", "a"));
        _logos.ObterAsync(DonoDaLogo.Empresa, Empresa, Ct).ThrowsAsync(Erro.NaoEncontrado());

        Assert.Null(await Porta.ObterAsync(DonoDoLogo.Cliente, Ct));
        Assert.Null(await Porta.ObterAsync(DonoDoLogo.Empresa, Ct));
    }

    [Fact]
    public async Task Outros_erros_nao_viram_logo_ausente()
    {
        _logos.ObterAsync(DonoDaLogo.Cliente, Falsos.Cliente, Ct).ThrowsAsync(Erro.Interno());

        await Assert.ThrowsAsync<ErroAplicacaoException>(() => Porta.ObterAsync(DonoDoLogo.Cliente, Ct));
    }
}
