using OmrEngine.Layouts;
using OpenCvSharp;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class MotorDoDesenhoTestes
{
    private static readonly MotorDoDesenho Motor = new();
    private static readonly PerfilDeVersao Perfil = PerfilDeVersao.PerfilEfetivo("1.2", null, 10);

    private static GeometriaGerada Geometria()
        => GeometriaDoDesenho.Bolhas(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo()), Perfil);

    private static byte[] Master(DocumentoDesenho documento)
        => new DesenhistaDeMaster().Desenhar(documento, Perfil, LogosDoDesenho.Nenhum).Png;

    [Fact]
    public void Layout_do_motor_com_as_letras_das_flags_pela_posicao_e_o_codigo_por_letra()
    {
        var json = Motor.SerializarLayout("7", "1.2", Geometria());

        var layout = TemplateLayoutJson.Desserializar(json);
        Assert.Equal(("7", "1.2", 2480, 3508, 23.0), (layout.Id, layout.Versao, layout.LarguraMaster, layout.AlturaMaster, layout.RaioBolha));
        Assert.Empty(layout.Fiduciais);
        Assert.Equal(Enumerable.Range(1, 20), layout.Questoes.Select(q => q.Numero));
        Assert.Equal("ABCD", string.Concat(layout.Questoes[0].Alternativas.Select(a => a.Letra)));
        Assert.Equal(
            [("ausente", '1'), ("deficiente", '2'), ("abandono", '3'), ("transferido", '4')],
            layout.Flags.Select(f => (f.Key, f.Value.Letra)));
        Assert.Equal("ABCDEFGHIJ", string.Concat(layout.CodigoDeficiencia.Select(b => b.Letra)));
        Assert.Equal((100.0, 100.0, 540.0, 540.0), (layout.Qr.X, layout.Qr.Y, layout.Qr.Largura, layout.Qr.Altura));
    }

    [Fact]
    public void A_geometria_volta_do_layout_json()
    {
        var geometria = Geometria();

        var lida = Motor.LerGeometria(Motor.SerializarLayout("7", "1.2", geometria));

        Assert.Equal(geometria.RaioBolha, lida.RaioBolha);
        Assert.Equal(geometria.Qr, lida.Qr);
        Assert.Equal(geometria.Circulos(), lida.Circulos());
        Assert.Equal(geometria.Flags.Select(f => f.Nome), lida.Flags.Select(f => f.Nome));
        Assert.Equal(geometria.Codigo.Select(c => c.Letra), lida.Codigo.Select(c => c.Letra));
    }

    [Fact]
    public void Layout_de_outra_largura_e_escalado_para_2480()
    {
        var json = """
            { "id": "1", "versao": "1.2", "larguraMaster": 1240, "alturaMaster": 1754, "raioBolha": 11.5, "fiduciais": [],
              "qr": { "x": 50, "y": 50, "largura": 270, "altura": 270 },
              "questoes": [ { "numero": 1, "alternativas": [ { "letra": "A", "x": 200, "y": 800.25, "raio": 11.5 } ] } ],
              "flags": {}, "codigoDeficiencia": [] }
            """;

        var geometria = Motor.LerGeometria(json);

        Assert.Equal(23, geometria.RaioBolha);
        Assert.Equal(new Area(100, 100, 540, 540), geometria.Qr);
        Assert.Equal(new Circulo(400, 1600.5, 23), geometria.Questoes[0].Alternativas[0]);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "larguraMaster": 2480, "questoes": [], "flags": {}, "codigoDeficiencia": [] }""")]
    [InlineData("""{ "larguraMaster": 2480, "qr": { "x": 1, "y": 1, "largura": 1, "altura": 1 }, "flags": {}, "codigoDeficiencia": [] }""")]
    [InlineData("""{ "larguraMaster": 0, "qr": { "x": 1, "y": 1, "largura": 1, "altura": 1 }, "questoes": [], "flags": {}, "codigoDeficiencia": [] }""")]
    public void Layout_incompleto_e_dado_invalido(string json)
        => Assert.Throws<InvalidDataException>(() => Motor.LerGeometria(json));

    [Fact]
    public void Referencia_e_deteccao_do_master_desenhado()
    {
        var master = Master(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo()));

        using var referencia = Cv2.ImDecode(Motor.GerarReferencia(master), ImreadModes.Unchanged);
        var detectados = Motor.DetectarBolhas(master);

        Assert.Equal((620, 877, 1), (referencia.Width, referencia.Height, referencia.Channels()));
        var previstas = Geometria().Circulos().ToList();
        Assert.Equal(previstas.Count, detectados.Count);
        Assert.All(previstas, p => Assert.Contains(detectados, d => Math.Abs(d.X - p.X) <= 1 && Math.Abs(d.Y - p.Y) <= 1));
    }

    [Fact]
    public void Agrupamento_do_desenho_valido_nao_tem_problema()
        => Assert.Null(Motor.VerificarAgrupamento(DesenhosDeTeste.Padrao(), 4));

    [Fact]
    public void Colunas_proximas_demais_para_separar_sao_problema()
    {
        var documento = DesenhosDeTeste.Trocando(["g1"], DesenhosDeTeste.Grade(passoColuna: 500));

        Assert.Equal("agrupamento", Motor.VerificarAgrupamento(documento, 4)!.Codigo);
    }

    [Fact]
    public void Ultima_coluna_incompleta_com_codigo_de_cinco_por_linha_nao_e_problema()
    {
        var grade = DesenhosDeTeste.Grade(colunas: 3, porColuna: 14, alternativas: 5, passoColuna: 700) with { Quantidade = 41 };
        var documento = DesenhosDeTeste.Trocando(["g1"], grade, DesenhosDeTeste.Codigo());

        Assert.Null(Motor.VerificarAgrupamento(documento, 5));
    }

    [Fact]
    public void Conta_as_questoes_dos_aneis_e_falha_com_bolha_solta()
    {
        var aneis = Geometria().Questoes.SelectMany(q => q.Alternativas).ToList();

        Assert.Equal(20, Motor.ContarQuestoes(aneis, 4, 4));
        Assert.Null(Motor.ContarQuestoes([.. aneis, new Circulo(2000, 3000, 23)], 4, 4));
        Assert.Equal(0, Motor.ContarQuestoes([], 4, 4));
    }
}
