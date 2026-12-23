using OpenCvSharp;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho;
using SistemaCorrecao.Testes.Unidade.Apoio;
using SkiaSharp;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class DesenhistaDeMasterTestes
{
    private static readonly DesenhistaDeMaster Desenhista = new();
    private static readonly PerfilDeVersao Perfil = PerfilDeVersao.PerfilEfetivo("1.2", null, 10);

    private static Mat Desenhar(DocumentoDesenho documento, LogosDoDesenho? logos = null, int largura = 2480)
        => Cv2.ImDecode(Desenhista.Desenhar(documento, Perfil, logos ?? LogosDoDesenho.Nenhum, largura).Png, ImreadModes.Unchanged);

    private static Mat Desenhar(params ElementoDoDesenho[] elementos) => Desenhar(DesenhosDeTeste.Documento(elementos));

    private static byte Pixel(Mat imagem, int x, int y) => imagem.At<byte>(y, x);

    private static int Escuros(Mat imagem, int x, int y, int largura, int altura, int limite = 150)
    {
        using var recorte = new Mat(imagem, new Rect(x, y, largura, altura));
        using var mascara = new Mat();
        Cv2.Threshold(recorte, mascara, limite, 255, ThresholdTypes.BinaryInv);
        return Cv2.CountNonZero(mascara);
    }

    /// <summary>Caixa envolvente do que não é branco (nulo = página em branco).</summary>
    private static Rect? Tinta(Mat imagem)
    {
        using var mascara = new Mat();
        Cv2.Threshold(imagem, mascara, 250, 255, ThresholdTypes.BinaryInv);
        using var pontos = new Mat();
        Cv2.FindNonZero(mascara, pontos);
        return pontos.Empty() ? null : Cv2.BoundingRect(pontos);
    }

    [Fact]
    public void Pagina_a4_em_tons_de_cinza_e_o_qr_e_os_campos_nao_sao_impressos()
    {
        using var imagem = Desenhar([DesenhosDeTeste.Qr(), .. DesenhosDeTeste.Campos()]);

        Assert.Equal((2480, 3508, 1), (imagem.Width, imagem.Height, imagem.Channels()));
        Assert.Null(Tinta(imagem));
    }

    [Theory]
    [InlineData(14, 1)]
    [InlineData(23, 3)]
    [InlineData(44, 11)]
    public void Anel_com_a_borda_externa_no_raio_e_a_espessura_para_dentro(int raio, int espessura)
    {
        var quadro = DesenhosDeTeste.Flags(x: 1000, y: 1000, nomes: ["a"]) with { Itens = [new FlagDoQuadro("a")] };
        using var imagem = Desenhar(DesenhosDeTeste.Documento(quadro) with { Bolha = new BolhaDoDesenho(raio, espessura) });

        Assert.Equal(new Rect(1000 - raio, 1000 - raio, (2 * raio) + 1, (2 * raio) + 1), Tinta(imagem));
        Assert.Equal(255, Pixel(imagem, 1000, 1000));
        for (var i = 0; i < espessura; i++)
        {
            Assert.InRange(Pixel(imagem, 1000 - raio + i, 1000), 0, 100);
        }

        Assert.InRange(Pixel(imagem, 1000 - raio + espessura, 1000), 200, 255);
    }

    [Fact]
    public void Grade_imprime_numeros_cabecalho_e_bolhas_nas_caixas_do_contrato()
    {
        var grade = DesenhosDeTeste.Grade(x: 400, y: 1600, colunas: 1, porColuna: 2) with { CabecalhoDeLetras = true };
        using var imagem = Desenhar(grade);

        // Número: borda direita em cx − 1,7R = 360,9; largura 3,2R = 73,6.
        Assert.True(Escuros(imagem, 287, 1586, 74, 28) > 20);
        Assert.Equal(0, Escuros(imagem, 362, 1570, 14, 60));
        Assert.Equal(0, Escuros(imagem, 250, 1586, 37, 28));
        // Letra do cabeçalho: centrada em cx, borda inferior em cy − 1,7R = 1560,9.
        Assert.True(Escuros(imagem, 382, 1533, 37, 28) > 20);
        Assert.Equal(0, Escuros(imagem, 382, 1562, 37, 14));
        Assert.Equal(255, Pixel(imagem, 400, 1600));
        Assert.InRange(Pixel(imagem, 377, 1600), 0, 100);
        Assert.InRange(Pixel(imagem, 647, 1690), 0, 100);
    }

    [Fact]
    public void Numeracao_desligada_nao_imprime_os_numeros()
    {
        using var imagem = Desenhar(DesenhosDeTeste.Grade(colunas: 1, porColuna: 1) with { Numeracao = false });

        Assert.Equal(new Rect(377, 1577, 317, 47), Tinta(imagem));
    }

    [Fact]
    public void Letra_dentro_da_bolha_e_cinza_claro()
    {
        var grade = DesenhosDeTeste.Grade(colunas: 1, porColuna: 1) with { Numeracao = false, LetraNaBolha = true };
        using var com = Desenhar(grade);
        using var sem = Desenhar(grade with { LetraNaBolha = false });

        using var miolo = new Mat(com, new Rect(400 - 14, 1600 - 14, 29, 29));
        using var mioloSem = new Mat(sem, new Rect(400 - 14, 1600 - 14, 29, 29));
        Cv2.MinMaxLoc(miolo, out double minimo, out double _);
        Cv2.MinMaxLoc(mioloSem, out double minimoSem, out double _);
        Assert.InRange(minimo, 160, 200);
        Assert.Equal(255, minimoSem);
    }

    [Fact]
    public void Rotulo_da_flag_fica_a_direita_da_bolha_e_o_codigo_leva_as_letras()
    {
        using var imagem = Desenhar(DesenhosDeTeste.Flags(x: 400, y: 900), DesenhosDeTeste.Codigo());

        // Rótulo: borda esquerda em cx + 1,7R = 439,1.
        Assert.True(Escuros(imagem, 440, 884, 200, 33) > 50);
        Assert.Equal(0, Escuros(imagem, 424, 884, 15, 33));
        // Letra cinza no miolo da primeira bolha do código.
        using var miolo = new Mat(imagem, new Rect(1400 - 14, 945 - 14, 29, 29));
        Cv2.MinMaxLoc(miolo, out double minimo, out double _);
        Assert.InRange(minimo, 160, 200);
    }

    [Fact]
    public void Retangulo_tem_o_traco_para_dentro_e_o_preenchimento_cinza()
    {
        var retangulo = new ElementoRetangulo("r", 1000, 1000, 200, 100, 5);
        using var vazio = Desenhar(retangulo);
        using var cinza = Desenhar(retangulo with { Preenchimento = PreenchimentoDoRetangulo.Cinza });

        Assert.Equal(new Rect(1000, 1000, 200, 100), Tinta(vazio));
        Assert.Equal((0, 0, 255), (Pixel(vazio, 1000, 1000), Pixel(vazio, 1004, 1050), Pixel(vazio, 1005, 1050)));
        Assert.Equal((0, 128), (Pixel(cinza, 1199, 1099), Pixel(cinza, 1100, 1050)));
    }

    [Theory]
    [InlineData(OrientacaoDaLinha.Horizontal, 300, 6)]
    [InlineData(OrientacaoDaLinha.Vertical, 6, 300)]
    public void Linha_ocupa_a_caixa_inteira(OrientacaoDaLinha orientacao, int largura, int altura)
    {
        using var imagem = Desenhar(new ElementoLinha("l", 1000, 1000, 300, orientacao, 6));

        Assert.Equal(new Rect(1000, 1000, largura, altura), Tinta(imagem));
        Assert.Equal(largura * altura, Escuros(imagem, 1000, 1000, largura, altura));
    }

    [Fact]
    public void Ordem_de_pintura_e_a_da_lista()
    {
        var linha = new ElementoLinha("l", 1000, 1020, 200, OrientacaoDaLinha.Horizontal, 10);
        var cinza = new ElementoRetangulo("r", 1000, 1000, 200, 100, 2, PreenchimentoDoRetangulo.Cinza);

        using var linhaPorCima = Desenhar(cinza, linha);
        using var cinzaPorCima = Desenhar(linha, cinza);

        Assert.Equal((0, 128), (Pixel(linhaPorCima, 1100, 1025), Pixel(cinzaPorCima, 1100, 1025)));
    }

    [Theory]
    [InlineData(AlinhamentoDoTexto.Esquerda)]
    [InlineData(AlinhamentoDoTexto.Centro)]
    [InlineData(AlinhamentoDoTexto.Direita)]
    public void Texto_fica_nas_caixas_de_glifos_medidas_com_a_margem_e_o_alinhamento(AlinhamentoDoTexto alinhamento)
    {
        var texto = new ElementoTexto(
            "t", 500, 500, 900, 400, "Instruções gerais do cartão\nSegunda linha", 14, false, alinhamento);
        var documento = DesenhosDeTeste.Documento(texto);

        using var imagem = Desenhar(documento);
        var linhas = Desenhista.MedirTextos(documento)["t"];

        Assert.Equal(2, linhas.Count);
        var tinta = Tinta(imagem)!.Value;
        var esquerda = linhas.Min(l => l.X);
        var direita = linhas.Max(l => l.Direita);
        Assert.InRange(tinta.X, esquerda - 1, esquerda + 2);
        Assert.InRange(tinta.X + tinta.Width, direita - 2, direita + 1);
        Assert.InRange(tinta.Y, linhas[0].Y - 1, linhas[0].Y + 2);
        Assert.InRange(tinta.Y + tinta.Height, linhas[1].Base - 2, linhas[1].Base + 1);
        switch (alinhamento)
        {
            case AlinhamentoDoTexto.Esquerda:
                Assert.InRange(linhas[0].X, 522, 532);
                break;
            case AlinhamentoDoTexto.Direita:
                Assert.InRange(linhas[0].Direita, 1366, 1377);
                break;
            default:
                Assert.InRange((linhas[0].X + linhas[0].Direita) / 2, 946, 954);
                break;
        }

        Assert.InRange(linhas[0].Y, 524, 545);
    }

    [Fact]
    public void Texto_longo_quebra_por_palavra_e_o_que_nao_cabe_e_cortado_com_aviso()
    {
        var palavras = string.Join(' ', Enumerable.Repeat("palavra", 30));
        var texto = new ElementoTexto("t", 500, 500, 700, 160, palavras, 12);
        var documento = DesenhosDeTeste.Documento(texto);

        var desenhado = Desenhista.Desenhar(documento, Perfil, LogosDoDesenho.Nenhum);
        var linhas = Desenhista.MedirTextos(documento)["t"];

        var aviso = Assert.Single(desenhado.Avisos);
        Assert.Equal(("texto-cortado", "t"), (aviso.Codigo, aviso.ElementoId));
        Assert.Single(linhas);
        Assert.All(linhas, l => Assert.True(l.Direita <= 1200 - 24 && l.Base <= 660));
        using var imagem = Cv2.ImDecode(desenhado.Png, ImreadModes.Unchanged);
        var tinta = Tinta(imagem)!.Value;
        Assert.True(tinta.X >= 500 && tinta.X + tinta.Width <= 1200 && tinta.Y >= 500 && tinta.Y + tinta.Height <= 660);
    }

    [Fact]
    public void Caixa_de_texto_com_e_sem_borda()
    {
        var caixa = new ElementoCaixaDeTexto("c", 1000, 1000, 400, 200, 4, "Atenção", 12, true);
        using var com = Desenhar(caixa);
        using var sem = Desenhar(caixa with { Espessura = 0 });

        Assert.Equal(new Rect(1000, 1000, 400, 200), Tinta(com));
        Assert.Equal(0, Pixel(com, 1003, 1100));
        var texto = Tinta(sem)!.Value;
        Assert.True(texto.X >= 1024 && texto.Y >= 1024 && texto.X + texto.Width < 1376);
    }

    private static ImagemDeLogo Logo(int largura, int altura, SKColor cor)
    {
        using var bitmap = new SKBitmap(largura, altura);
        bitmap.Erase(cor);
        using var imagem = SKImage.FromBitmap(bitmap);
        using var dados = imagem.Encode(SKEncodedImageFormat.Png, 100);
        return new ImagemDeLogo(dados.ToArray(), "image/png");
    }

    [Fact]
    public void Logo_entra_inteiro_sem_distorcao_e_centrado_na_caixa()
    {
        var logo = new ElementoLogo("lg", 1000, 1000, 400, 400, DonoDoLogo.Cliente);
        var logos = new LogosDoDesenho(Cliente: Logo(200, 100, SKColors.Black));
        var documento = DesenhosDeTeste.Documento(logo);

        using var imagem = Desenhar(documento, logos);

        Assert.Equal(new Rect(1000, 1100, 400, 200), Tinta(imagem));
        Assert.Equal([new Area(1000, 1100, 400, 200)], Desenhista.MedirTextos(documento, logos)["lg"]);
        Assert.False(Desenhista.MedirTextos(documento).ContainsKey("lg"));
    }

    [Fact]
    public void Logo_colorido_sai_em_cinza()
    {
        var logo = new ElementoLogo("lg", 1000, 1000, 100, 100, DonoDoLogo.Empresa);

        using var imagem = Desenhar(DesenhosDeTeste.Documento(logo), new LogosDoDesenho(Empresa: Logo(10, 10, SKColors.Red)));

        Assert.InRange(Pixel(imagem, 1050, 1050), 30, 100);
    }

    /// <summary>JPEG de celular: 200 × 100 gravado deitado, com a orientação 6 (girar 90° no sentido horário).</summary>
    [Fact]
    public void Logo_segue_a_orientacao_do_exif()
    {
        using var bitmap = new SKBitmap(200, 100);
        using (var tela = new SKCanvas(bitmap))
        {
            tela.Clear(SKColors.White);
            using var preto = new SKPaint { Color = SKColors.Black };
            tela.DrawRect(new SKRect(0, 0, 100, 100), preto);
        }

        using var dados = bitmap.Encode(SKEncodedImageFormat.Jpeg, 100);
        var jpeg = ComOrientacao(dados.ToArray(), 6);
        var logo = new ElementoLogo("lg", 1000, 1000, 400, 400, DonoDoLogo.Cliente);
        var logos = new LogosDoDesenho(Cliente: new ImagemDeLogo(jpeg, "image/jpeg"));

        using var imagem = Desenhar(DesenhosDeTeste.Documento(logo), logos);

        Assert.Equal([new Area(1100, 1000, 200, 400)], Desenhista.MedirTextos(DesenhosDeTeste.Documento(logo), logos)["lg"]);
        // A metade preta, que estava à esquerda, vai para cima.
        Assert.InRange(Pixel(imagem, 1200, 1100), 0, 40);
        Assert.InRange(Pixel(imagem, 1200, 1300), 220, 255);
        Assert.Equal(255, Pixel(imagem, 1050, 1100));
    }

    [Fact]
    public void Logo_grande_demais_nao_e_decodificado()
    {
        var logo = new ElementoLogo("lg", 1000, 1000, 300, 200, DonoDoLogo.Cliente);
        var logos = new LogosDoDesenho(Cliente: new ImagemDeLogo(Imagens.Png(LogoHelper.LadoMaximo + 1, 1), "image/png"));

        using var imagem = Desenhar(DesenhosDeTeste.Documento(logo), logos);

        // Vale como logo ausente: só a caixa.
        Assert.Equal(new Rect(1000, 1000, 300, 200), Tinta(imagem));
        Assert.Equal(255, Pixel(imagem, 1150, 1100));
        Assert.False(Desenhista.MedirTextos(DesenhosDeTeste.Documento(logo), logos).ContainsKey("lg"));
    }

    /// <summary>Insere, logo depois do início do JPEG, um EXIF só com a orientação.</summary>
    private static byte[] ComOrientacao(byte[] jpeg, byte orientacao)
    {
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'I', (byte)'I', 0x2A, 0, 8, 0, 0, 0,
            1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, orientacao, 0, 0, 0,
            0, 0, 0, 0,
        ];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    [Fact]
    public void Logo_ausente_vira_uma_caixa_vazia()
    {
        using var imagem = Desenhar(new ElementoLogo("lg", 1000, 1000, 300, 200, DonoDoLogo.Cliente));

        Assert.Equal(new Rect(1000, 1000, 300, 200), Tinta(imagem));
        Assert.Equal(255, Pixel(imagem, 1150, 1100));
    }

    [Fact]
    public void Previa_em_largura_menor_mantem_a_proporcao()
    {
        using var imagem = Desenhar(
            DesenhosDeTeste.Documento(new ElementoLinha("l", 1000, 1000, 400, OrientacaoDaLinha.Horizontal, 8)),
            largura: 1240);

        Assert.Equal((1240, 1754), (imagem.Width, imagem.Height));
        Assert.Equal(new Rect(500, 500, 200, 4), Tinta(imagem));
    }

    private static ElementoTexto Titulo(
        string familia = "DejaVu Sans", bool negrito = false, bool italico = false, bool sublinhado = false,
        string cor = "#000000", string texto = "Avaliação")
        => new("t", 500, 500, 1000, 200, texto, 24, negrito, Familia: familia, Italico: italico, Sublinhado: sublinhado, Cor: cor);

    private static byte[] Bytes(ElementoDoDesenho elemento)
        => Desenhista.Desenhar(DesenhosDeTeste.Documento(elemento), Perfil, LogosDoDesenho.Nenhum).Png;

    [Fact]
    public void Desenhar_CadaFamiliaEEstilo_DeveGerarDesenhoProprio()
    {
        var variantes = FamiliasDeFonte.Todas
            .SelectMany(f => new[] { Titulo(f), Titulo(f, negrito: true), Titulo(f, italico: true) })
            .Select(Bytes)
            .Select(Convert.ToBase64String)
            .ToList();

        Assert.Equal(18, variantes.Distinct().Count());
    }

    [Fact]
    public void Desenhar_SemCor_DeveContinuarEmTonsDeCinza()
    {
        using var preto = Desenhar(Titulo());
        using var cinza = Desenhar(Titulo(cor: "#404040"));

        Assert.Equal(1, preto.Channels());
        Assert.Equal(1, cinza.Channels());
        Assert.Equal(64, Escuro(cinza));
    }

    [Fact]
    public void Desenhar_TextoColorido_DeveGerarMasterColorido()
    {
        using var imagem = Desenhar(Titulo(negrito: true, cor: "#c00000"));

        // Opaco: o PNG sai em RGB.
        Assert.Equal(3, imagem.Channels());
        var tinta = imagem.At<Vec3b>(Vermelho(imagem).Y, Vermelho(imagem).X);
        // OpenCV lê em BGRA.
        Assert.Equal((0, 0, 0xC0), (tinta.Item0, tinta.Item1, tinta.Item2));
    }

    [Fact]
    public void Desenhar_Sublinhado_DeveTracarSobOTextoEContarNasCaixas()
    {
        var sem = Desenhista.MedirTextos(DesenhosDeTeste.Documento(Titulo(texto: "nome")))["t"].Single();
        var com = Desenhista.MedirTextos(DesenhosDeTeste.Documento(Titulo(texto: "nome", sublinhado: true)))["t"].Single();
        using var imagem = Desenhar(Titulo(texto: "nome", sublinhado: true));

        Assert.True(com.Base > sem.Base, $"{com} não desce além de {sem}");
        var tinta = Tinta(imagem)!.Value;
        Assert.InRange(tinta.Y + tinta.Height, com.Base - 2, com.Base + 1);
        // O traço ocupa a largura da linha: a faixa do sublinhado é quase toda escura.
        var faixa = Escuros(imagem, com.X + 2, tinta.Y + tinta.Height - 2, com.Largura - 4, 1);
        Assert.True(faixa > (com.Largura - 4) * 0.9, $"{faixa} de {com.Largura - 4}");
    }

    [Fact]
    public void Desenhar_SublinhadoCoberto_DeveValerParaACorDoTexto()
    {
        using var imagem = Desenhar(Titulo(texto: "nome", sublinhado: true, cor: "#c00000"));
        var area = Desenhista.MedirTextos(DesenhosDeTeste.Documento(Titulo(texto: "nome", sublinhado: true)))["t"].Single();

        var traco = imagem.At<Vec3b>(Tinta4(imagem).Y + Tinta4(imagem).Height - 2, area.X + (area.Largura / 2));

        Assert.Equal((0, 0, 0xC0), (traco.Item0, traco.Item1, traco.Item2));
    }

    private static int Escuro(Mat cinza)
    {
        Cv2.MinMaxLoc(cinza, out double minimo, out _);
        return (int)minimo;
    }

    /// <summary>Um pixel do miolo do traço: o de menor azul entre os não brancos.</summary>
    private static Point Vermelho(Mat colorida)
    {
        var (linhas, colunas) = (colorida.Rows, colorida.Cols);
        for (var y = 0; y < linhas; y++)
        {
            for (var x = 0; x < colunas; x++)
            {
                var p = colorida.At<Vec3b>(y, x);
                if (p.Item0 == 0 && p.Item1 == 0 && p.Item2 == 0xC0)
                {
                    return new Point(x, y);
                }
            }
        }

        throw new InvalidOperationException("Sem pixel vermelho.");
    }

    private static Rect Tinta4(Mat colorida)
    {
        using var cinza = new Mat();
        Cv2.CvtColor(colorida, cinza, ColorConversionCodes.BGR2GRAY);
        return Tinta(cinza)!.Value;
    }

    private static readonly Guid Fundo = Guid.Parse("7b1c9c0e-0000-4000-8000-000000000001");
    private static readonly Guid Marca = Guid.Parse("7b1c9c0e-0000-4000-8000-000000000002");

    private static ImagemDoDesenho Solida(int largura, int altura, SKColor cor)
    {
        using var bitmap = new SKBitmap(largura, altura);
        bitmap.Erase(cor);
        using var dados = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return new ImagemDoDesenho(dados.ToArray(), largura, altura);
    }

    private static ImagensDoDesenho Repositorio(params (Guid Id, ImagemDoDesenho Imagem)[] imagens)
        => new(imagens.ToDictionary(i => i.Id, i => i.Imagem));

    private static DocumentoDesenho ComPagina(
        FundoDaPagina? fundo = null, MarcaDagua? marca = null, params ElementoDoDesenho[] elementos)
    {
        var documento = DesenhosDeTeste.Documento(elementos);
        return documento with { Pagina = documento.Pagina with { Fundo = fundo, MarcaDagua = marca } };
    }

    private static FundoDaPagina FundoEmImagem(double opacidade) => new(TipoDeFundo.Imagem, ImagemId: Fundo, Opacidade: opacidade);

    private static Mat Desenhar(DocumentoDesenho documento, ImagensDoDesenho imagens, int largura = 2480)
        => Cv2.ImDecode(
            Desenhista.Desenhar(documento, Perfil, LogosDoDesenho.Nenhum, largura, imagens).Png, ImreadModes.Grayscale);

    [Theory]
    [InlineData(0.5, 0.5, false)]
    [InlineData(0.2, 0.24, true)]
    [InlineData(0.5, 0.05, false)]
    public void MedirFundo_PretoSobrePreto_DeveDizerSeACamadaCompostaEscurece(double doFundo, double daMarca, bool aceito)
    {
        var documento = ComPagina(FundoEmImagem(doFundo), new MarcaDagua(Marca, daMarca));
        var imagens = Repositorio(
            (Fundo, Solida(100, 140, SKColors.Black)), (Marca, Solida(100, 100, SKColors.Black)));

        var percentil = Desenhista.MedirFundo(documento, imagens);

        Assert.Equal(aceito, percentil >= ValidadorDeDesenho.CinzaMinimoDoFundo);
    }

    [Fact]
    public void MedirFundo_SemFundoNemMarca_DeveSer255()
        => Assert.Equal(255, Desenhista.MedirFundo(DesenhosDeTeste.Padrao(), ImagensDoDesenho.Nenhuma));

    [Fact]
    public void MedirFundo_CorEImagemDeAlfa_DeveUsarOCinzaDaCamada()
    {
        Assert.Equal(
            240, Desenhista.MedirFundo(ComPagina(new FundoDaPagina(TipoDeFundo.Cor, "#f0f0f0")), ImagensDoDesenho.Nenhuma));
        // Transparência compõe sobre o que está atrás.
        var documento = ComPagina(marca: new MarcaDagua(Marca, 0.5, 100));
        var invisivel = Repositorio((Marca, Solida(100, 140, SKColors.Transparent)));
        Assert.Equal(255, Desenhista.MedirFundo(documento, invisivel));
    }

    [Fact]
    public void Desenhar_ComFundo_DeveLimparODiscoDeCadaBolhaEARegiaoDoQr()
    {
        var quadro = DesenhosDeTeste.Flags(x: 1000, y: 1500);
        var documento = ComPagina(
            new FundoDaPagina(TipoDeFundo.Cor, "#f0f0f0"), elementos: [DesenhosDeTeste.Qr(100, 100), quadro]);

        using var imagem = Desenhar(documento, ImagensDoDesenho.Nenhuma);

        // Raio 23: disco de 1,6R + 8 = 44,8 pontos.
        Assert.Equal(255, Pixel(imagem, 1000 - 40, 1500));
        Assert.Equal(255, Pixel(imagem, 1000, 1500 - 43));
        Assert.Equal(240, Pixel(imagem, 1000 - 50, 1500));
        Assert.Equal(255, Pixel(imagem, 101, 101));
        Assert.Equal(255, Pixel(imagem, 630, 630));
        Assert.Equal(240, Pixel(imagem, 660, 660));
        Assert.Equal(240, Pixel(imagem, 5, 3500));
    }

    [Fact]
    public void Desenhar_ComFundo_DeveLimparODiscoSobAsBolhasDaGradeEDoCodigo()
    {
        var grade = DesenhosDeTeste.Grade();
        var codigo = DesenhosDeTeste.Codigo(x: 1400, y: 945);
        var documento = ComPagina(new FundoDaPagina(TipoDeFundo.Cor, "#f0f0f0"), elementos: [grade, codigo]);
        var perfil = DesenhosDeTeste.Template(codigo: 10).PerfilEfetivo();

        using var imagem = Cv2.ImDecode(
            Desenhista.Desenhar(documento, perfil, LogosDoDesenho.Nenhum).Png, ImreadModes.Grayscale);

        // Raio 23: disco de 44,8 pontos à volta do centro de cada bolha, e fundo logo fora dele.
        foreach (var (x, y) in new[] { (grade.X, grade.Y), (codigo.X, codigo.Y) })
        {
            Assert.Equal(255, Pixel(imagem, x - 40, y));
            Assert.Equal(255, Pixel(imagem, x, y - 43));
            Assert.Equal(240, Pixel(imagem, x - 30, y - 45));
        }
    }

    [Fact]
    public void Desenhar_FundoEmImagem_DeveCobrirAPaginaCortandoOExcesso()
    {
        // Imagem deitada: metade esquerda preta. Cobrindo a página em pé, só o meio aparece.
        using var bitmap = new SKBitmap(400, 100);
        using (var tela = new SKCanvas(bitmap))
        {
            tela.Clear(SKColors.White);
            using var preto = new SKPaint { Color = SKColors.Black };
            tela.DrawRect(0, 0, 200, 100, preto);
        }

        using var dados = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var imagens = Repositorio((Fundo, new ImagemDoDesenho(dados.ToArray(), 400, 100)));

        using var imagem = Desenhar(ComPagina(FundoEmImagem(0.5)), imagens);

        Assert.InRange(Pixel(imagem, 2, 2), 126, 129);
        Assert.InRange(Pixel(imagem, 1200, 3500), 126, 129);
        Assert.Equal(255, Pixel(imagem, 1280, 1700));
        Assert.Equal(255, Pixel(imagem, 2470, 5));
    }

    [Fact]
    public void Desenhar_MarcaDagua_DeveEscalarGirarECentrar()
    {
        var imagens = Repositorio((Marca, Solida(200, 100, SKColors.Black)));

        using var reta = Desenhar(ComPagina(marca: new MarcaDagua(Marca, 0.5, 40)), imagens);
        using var girada = Desenhar(ComPagina(marca: new MarcaDagua(Marca, 0.5, 40, 90, new PontoDaPagina(1000, 1000))), imagens);

        Assert.Equal(new Rect(744, 1506, 992, 496), Tinta(reta));
        Assert.Equal(new Rect(752, 504, 496, 992), Tinta(girada));
    }

    private static ElementoImagem Elemento(bool manter = true, double opacidade = 1)
        => new("img", 1000, 1000, 400, 400, Fundo, opacidade, manter);

    [Fact]
    public void Desenhar_Imagem_DeveManterAProporcaoOuEsticar()
    {
        var imagens = Repositorio((Fundo, Solida(200, 100, SKColors.Black)));

        using var inteira = Desenhar(ComPagina(elementos: Elemento()), imagens);
        using var esticada = Desenhar(ComPagina(elementos: Elemento(manter: false)), imagens);
        using var clara = Desenhar(ComPagina(elementos: Elemento(manter: false, opacidade: 0.5)), imagens);

        Assert.Equal(new Rect(1000, 1100, 400, 200), Tinta(inteira));
        Assert.Equal(new Rect(1000, 1000, 400, 400), Tinta(esticada));
        Assert.InRange(Pixel(clara, 1200, 1200), 126, 129);
    }

    [Fact]
    public void Desenhar_ImagemAusente_DeveSairComoCaixaVazia()
    {
        var documento = ComPagina(FundoEmImagem(0.3), new MarcaDagua(Marca), Elemento());

        using var imagem = Desenhar(documento, ImagensDoDesenho.Nenhuma);

        Assert.Equal(new Rect(1000, 1000, 400, 400), Tinta(imagem));
        Assert.Equal(255, Pixel(imagem, 1200, 1200));
    }

    [Fact]
    public void Desenhar_ImagemComCor_DeveSairColorida()
    {
        var imagens = Repositorio((Fundo, Solida(10, 10, SKColors.Red)));

        using var imagem = Desenhar(ComPagina(elementos: Elemento()), imagens: imagens, largura: 2480);
        var png = Desenhista.Desenhar(ComPagina(elementos: Elemento()), Perfil, LogosDoDesenho.Nenhum, imagens: imagens).Png;
        using var colorida = Cv2.ImDecode(png, ImreadModes.Unchanged);

        Assert.Equal(3, colorida.Channels());
        Assert.Equal((0, 0, 255), (colorida.At<Vec3b>(1200, 1200).Item0, colorida.At<Vec3b>(1200, 1200).Item1, colorida.At<Vec3b>(1200, 1200).Item2));
    }

    [Fact]
    public void MedirTextos_Imagem_DeveDarACaixaAjustadaQuandoMantemAProporcao()
    {
        var imagens = Repositorio((Fundo, Solida(200, 100, SKColors.Black)));

        var caixas = Desenhista.MedirTextos(ComPagina(elementos: Elemento()), imagens: imagens);
        var esticada = Desenhista.MedirTextos(ComPagina(elementos: Elemento(manter: false)), imagens: imagens);

        Assert.Equal([new Area(1000, 1100, 400, 200)], caixas["img"]);
        Assert.False(esticada.ContainsKey("img"));
    }

    [Fact]
    public void Desenhar_PiorCasoDe30Megapixels_DeveConcluir()
    {
        var grande = Solida(2480, 2480, SKColors.Gray);
        var ids = Enumerable.Range(1, 5).Select(i => new Guid(i, 0, 0, new byte[8])).ToList();
        var imagens = Repositorio(
            [.. ids.Select((id, i) => (id, i < 4 ? grande : Solida(2480, 2150, SKColors.Gray)))]);
        var elementos = ids.Select((id, i) => (ElementoDoDesenho)new ElementoImagem($"i{i}", 100, 100 + (i * 600), 500, 500, id))
            .ToArray();
        var documento = ComPagina(
            new FundoDaPagina(TipoDeFundo.Imagem, ImagemId: ids[0], Opacidade: 0.2),
            new MarcaDagua(ids[1], 0.2, 100),
            elementos);

        using var imagem = Desenhar(documento, imagens);
        var percentil = Desenhista.MedirFundo(documento, imagens);

        Assert.True(imagens.PorId.Values.Sum(i => (long)i.Largura * i.Altura) <= ValidadorDeDesenho.PixelsDasImagensMaximo);
        Assert.Equal((2480, 3508), (imagem.Width, imagem.Height));
        Assert.InRange(percentil, 0, 255);
    }
}
