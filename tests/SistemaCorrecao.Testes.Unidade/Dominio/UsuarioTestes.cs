using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Identidade.Domain;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Dominio;

public class UsuarioTestes
{
    [Fact]
    public void Construtor_AdminGeralComEmpresa_DeveLancarErro()
        => Assert.Throws<ErroAplicacaoException>(() => new Usuario(1, "Fulano de Tal", "a@b.com", Perfil.AdminGeral, "hash"));

    [Fact]
    public void Construtor_PerfilDeClienteSemEmpresa_DeveLancarErro()
        => Assert.Throws<ErroAplicacaoException>(() => new Usuario(null, "Fulano de Tal", "a@b.com", Perfil.Leitor, "hash"));

    [Fact]
    public void Construtor_DadosValidos_DeveNascerAtivoComTrocaDeSenhaEIdPublicoV7()
    {
        var usuario = new Usuario(1, "  Fulano de Tal  ", "  Fulano@Exemplo.COM ", Perfil.Leitor, "hash");

        Assert.True(usuario.Ativo);
        Assert.True(usuario.TrocaSenhaObrigatoria);
        Assert.Equal("fulano@exemplo.com", usuario.Email);
        Assert.Equal("Fulano de Tal", usuario.Nome);
        Assert.Equal('7', usuario.PublicId.ToString()[14]);
    }

    [Fact]
    public void DefinirSenha_PeloProprioUsuario_DeveEncerrarATrocaObrigatoria()
    {
        var usuario = new Usuario(1, "Fulano de Tal", "a@b.com", Perfil.Leitor, "hash");

        usuario.DefinirSenha("outro");

        Assert.False(usuario.TrocaSenhaObrigatoria);
        Assert.Equal("outro", usuario.SenhaHash);
    }

    [Theory]
    [InlineData(Perfil.AdminEmpresa)]
    [InlineData(Perfil.Operador)]
    public void AlterarPerfil_EntrePerfisDeEmpresa_DevePermitir(Perfil novo)
    {
        var usuario = new Usuario(1, "Fulano de Tal", "a@b.com", Perfil.Leitor, "hash");

        usuario.AlterarPerfil(novo);

        Assert.Equal(novo, usuario.Perfil);
    }

    [Fact]
    public void AlterarPerfil_ParaAdminGeral_DeveRemoverAEmpresa()
    {
        var usuario = new Usuario(1, "Fulano de Tal", "a@b.com", Perfil.AdminEmpresa, "hash");

        usuario.AlterarPerfil(Perfil.AdminGeral);

        Assert.Null(usuario.EmpresaId);
    }

    [Fact]
    public void AlterarPerfil_DeAdminGeralParaOutro_DeveRecusarPorFaltaDeEmpresa()
    {
        var usuario = new Usuario(null, "Fulano de Tal", "a@b.com", Perfil.AdminGeral, "hash");

        var erro = Assert.Throws<ErroAplicacaoException>(() => usuario.AlterarPerfil(Perfil.Leitor));

        Assert.Contains("perfil", erro.Errors!.Keys);
    }

    [Theory]
    [InlineData(Perfil.Leitor, true)]
    [InlineData(Perfil.Operador, true)]
    [InlineData(Perfil.AdminCliente, true)]
    [InlineData(Perfil.AdminEmpresa, false)]
    [InlineData(Perfil.AdminGeral, false)]
    public void AceitaVinculo_ConformePerfil_DeveSeguirContrato(Perfil perfil, bool esperado)
        => Assert.Equal(esperado, RegrasPerfil.AceitaVinculo(perfil));

    [Theory]
    [InlineData(Perfil.AdminCliente, Perfil.AdminCliente, true)]
    [InlineData(Perfil.AdminCliente, Perfil.AdminEmpresa, false)]
    [InlineData(Perfil.AdminEmpresa, Perfil.AdminEmpresa, true)]
    [InlineData(Perfil.AdminEmpresa, Perfil.AdminGeral, false)]
    [InlineData(Perfil.AdminGeral, Perfil.AdminGeral, true)]
    public void PodeConceder_ConformeHierarquia_DeveLimitarAoProprioNivel(Perfil concedente, Perfil concedido, bool esperado)
        => Assert.Equal(esperado, RegrasPerfil.PodeConceder(concedente, concedido));
}
