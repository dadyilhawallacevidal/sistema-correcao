using Xunit;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Testes.Unidade.Leitura;

public sealed class CartaoTestes
{
    private static Cartao Novo() => new(1, numero: 10, loteId: 2, loteArquivoId: 3, pagina: 1, simuladoId: null, "pagina.png");

    private static Cartao Em(EstadoCartao estado)
    {
        var cartao = Novo();
        cartao.IniciarLeitura();
        cartao.ConcluirLeitura(
            new Identificacao(SimuladoId: 5, AlunoId: 6, TurmaId: 7, UnidadeId: 8),
            estado,
            estado is EstadoCartao.Lido or EstadoCartao.Revisado or EstadoCartao.RequerRevisao ? 6 : null,
            leituraId: 9,
            "alinhada.png");
        return cartao;
    }

    [Fact]
    public void Nasce_recebido_na_versao_1()
    {
        var cartao = Novo();

        Assert.Equal((EstadoCartao.Recebido, 1), (cartao.Estado, cartao.Versao));
    }

    [Fact]
    public void O_fim_da_leitura_sobe_a_versao() => Assert.Equal(2, Em(EstadoCartao.Lido).Versao);

    [Fact]
    public void Recusa_versao_antiga_com_conflito()
    {
        var erro = Assert.Throws<ErroAplicacaoException>(() => Em(EstadoCartao.Lido).ExigirVersao(1));

        Assert.Equal((409, "conflito"), (erro.Status, erro.Codigo));
    }

    [Fact]
    public void Nao_confirma_com_pendencia()
    {
        var cartao = Em(EstadoCartao.RequerRevisao);

        Assert.Throws<ErroAplicacaoException>(() => cartao.Confirmar(temPendencia: true));
        Assert.Equal(EstadoCartao.RequerRevisao, cartao.Estado);
    }

    [Fact]
    public void Confirmar_leva_a_revisado_e_marca_a_decisao_humana()
    {
        var cartao = Em(EstadoCartao.RequerRevisao);

        cartao.Confirmar(temPendencia: false);

        Assert.Equal((EstadoCartao.Revisado, true, 3), (cartao.Estado, cartao.Confirmado, cartao.Versao));
    }

    [Fact]
    public void Descartar_libera_a_chave_do_aluno()
    {
        var cartao = Em(EstadoCartao.Lido);

        cartao.Descartar();

        Assert.Equal((EstadoCartao.Descartado, (long?)null), (cartao.Estado, cartao.AlunoValidoId));
        Assert.Throws<ErroAplicacaoException>(cartao.Descartar);
    }

    [Fact]
    public void Nao_descarta_cartao_em_processamento()
    {
        var cartao = Novo();
        cartao.IniciarLeitura();

        Assert.Throws<ErroAplicacaoException>(cartao.Descartar);
    }

    [Theory]
    [InlineData(EstadoCartao.Lido, true)]
    [InlineData(EstadoCartao.Revisado, true)]
    [InlineData(EstadoCartao.RequerRevisao, true)]
    [InlineData(EstadoCartao.NaoIdentificado, false)]
    [InlineData(EstadoCartao.Duplicado, false)]
    public void So_revisa_cartao_identificado_e_valido(EstadoCartao estado, bool revisavel)
        => Assert.Equal(revisavel, Em(estado).Revisavel);

    [Fact]
    public void Identificar_volta_o_cartao_para_a_fila_e_vale_nos_reprocessamentos()
    {
        var cartao = Em(EstadoCartao.NaoIdentificado);

        cartao.Identificar(simuladoId: 50, alunoId: 60, turmaId: 70, unidadeId: 80);

        Assert.Equal(EstadoCartao.Recebido, cartao.Estado);
        Assert.True(cartao.IdentificacaoManual);
        Assert.Equal(60, cartao.AlunoId);
        Assert.Null(cartao.AlunoValidoId);
    }

    [Fact]
    public void Tornar_valido_so_vale_para_duplicado()
    {
        Assert.Throws<ErroAplicacaoException>(() => Em(EstadoCartao.Lido).TornarValido(EstadoCartao.Lido));

        var duplicado = Em(EstadoCartao.Duplicado);
        duplicado.TornarValido(EstadoCartao.Lido);

        Assert.Equal((EstadoCartao.Lido, (long?)6), (duplicado.Estado, duplicado.AlunoValidoId));
    }

    [Fact]
    public void Nao_reprocessa_descartado()
    {
        var cartao = Em(EstadoCartao.Lido);
        cartao.Descartar();

        Assert.Throws<ErroAplicacaoException>(cartao.Reprocessar);
    }

    [Fact]
    public void Trunca_o_QR_longo()
    {
        var cartao = Novo();

        cartao.ConcluirLeitura(new Identificacao(new string('x', 500)), EstadoCartao.NaoIdentificado, null, null, null);

        Assert.Equal(Cartao.QrMaximo, cartao.QrConteudo!.Length);
    }

    [Theory]
    [InlineData(MotivosDeAlerta.NaoDecodificado, TipoAlerta.QrIlegivel)]
    [InlineData(MotivosDeAlerta.FormatoInvalido, TipoAlerta.QrIlegivel)]
    [InlineData(MotivosDeAlerta.SimuladoDesconhecido, TipoAlerta.QrIlegivel)]
    [InlineData(MotivosDeAlerta.MatriculaInexistente, TipoAlerta.AlunoDesconhecido)]
    [InlineData(MotivosDeAlerta.CartaoJaRecebido, TipoAlerta.Duplicado)]
    [InlineData(MotivosDeAlerta.TemplateDesconhecido, TipoAlerta.TemplateIncompativel)]
    [InlineData(MotivosDeAlerta.DiferenteDaProva, TipoAlerta.TemplateIncompativel)]
    [InlineData(MotivosDeAlerta.TipoNaoSuportado, TipoAlerta.TemplateIncompativel)]
    [InlineData(MotivosDeAlerta.SimuladoDiferenteDoLote, TipoAlerta.TemplateIncompativel)]
    [InlineData(MotivosDeAlerta.SimuladoForaDeAplicacao, TipoAlerta.TemplateIncompativel)]
    public void O_motivo_define_o_tipo_do_alerta(string motivo, TipoAlerta tipo)
        => Assert.Equal(tipo, new Alerta(1, 2, motivo).Tipo);

    [Fact]
    public void Resposta_decidida_por_pessoa_nao_e_sobrescrita_pelo_motor()
    {
        var resposta = new CartaoResposta(1, 2, 3);
        resposta.LidaPeloMotor(TipoResposta.Letra, 'A');
        resposta.Decidir(TipoResposta.Letra, 'B', usuarioId: 4, DateTime.UtcNow);

        resposta.LidaPeloMotor(TipoResposta.Branco, null);

        Assert.Equal((TipoResposta.Letra, (char?)'B', OrigemDaResposta.Revisao), (resposta.Resposta, resposta.Letra, resposta.Origem));
    }

    [Fact]
    public void Flag_decidida_por_pessoa_nao_e_sobrescrita_pelo_motor()
    {
        var flag = new CartaoFlag(1, 2, "ausente");
        flag.Decidir(true, usuarioId: 4, DateTime.UtcNow);

        flag.LidaPeloMotor(false);

        Assert.True(flag.Marcada);
    }
}
