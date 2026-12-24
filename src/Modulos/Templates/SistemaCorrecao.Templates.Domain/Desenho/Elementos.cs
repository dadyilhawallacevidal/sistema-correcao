using System.Text.Json.Serialization;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Domain.Desenho;

public enum AlinhamentoDoTexto
{
    [JsonStringEnumMemberName("esquerda")]
    Esquerda,

    [JsonStringEnumMemberName("centro")]
    Centro,

    [JsonStringEnumMemberName("direita")]
    Direita,
}

public enum PreenchimentoDoRetangulo
{
    [JsonStringEnumMemberName("nenhum")]
    Nenhum,

    [JsonStringEnumMemberName("cinza")]
    Cinza,
}

public enum FundoDaNumeracao
{
    [JsonStringEnumMemberName("nenhum")]
    Nenhum,

    [JsonStringEnumMemberName("cinza")]
    Cinza,
}

public enum OrientacaoDaLinha
{
    [JsonStringEnumMemberName("horizontal")]
    Horizontal,

    [JsonStringEnumMemberName("vertical")]
    Vertical,
}

public enum DonoDoLogo
{
    Cliente,
    Empresa,
}

/// <summary>
/// Um componente do desenho. Em elementos de caixa, <see cref="X"/> e <see cref="Y"/> são o canto superior esquerdo; na
/// grade, no quadro de flags e no código de deficiência, o centro da primeira bolha.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(ElementoQr), "Qr")]
[JsonDerivedType(typeof(ElementoRetangulo), "Retangulo")]
[JsonDerivedType(typeof(ElementoCaixaDeTexto), "CaixaDeTexto")]
[JsonDerivedType(typeof(ElementoLinha), "Linha")]
[JsonDerivedType(typeof(ElementoTexto), "Texto")]
[JsonDerivedType(typeof(ElementoLogo), "Logo")]
[JsonDerivedType(typeof(ElementoCampoAluno), "CampoAluno")]
[JsonDerivedType(typeof(ElementoGradeDeQuestoes), "GradeDeQuestoes")]
[JsonDerivedType(typeof(ElementoQuadroDeFlags), "QuadroDeFlags")]
[JsonDerivedType(typeof(ElementoCodigoDeficiencia), "CodigoDeficiencia")]
[JsonDerivedType(typeof(ElementoImagem), "Imagem")]
public abstract record ElementoDoDesenho(string Id, int X, int Y);

/// <summary>Região do QR; nada é impresso nela pelo desenho.</summary>
public sealed record ElementoQr(string Id, int X, int Y, int Largura, int Altura) : ElementoDoDesenho(Id, X, Y);

public sealed record ElementoRetangulo(
    string Id,
    int X,
    int Y,
    int Largura,
    int Altura,
    int Espessura,
    PreenchimentoDoRetangulo Preenchimento = PreenchimentoDoRetangulo.Nenhum) : ElementoDoDesenho(Id, X, Y);

/// <param name="Espessura">0 = sem borda.</param>
public sealed record ElementoCaixaDeTexto(
    string Id,
    int X,
    int Y,
    int Largura,
    int Altura,
    int Espessura,
    string Texto,
    int TamanhoFonte,
    bool Negrito = false,
    AlinhamentoDoTexto Alinhamento = AlinhamentoDoTexto.Esquerda,
    string Familia = FamiliasDeFonte.Padrao,
    bool Italico = false,
    bool Sublinhado = false,
    string Cor = CorDoDesenho.Preto) : ElementoDoDesenho(Id, X, Y);

public sealed record ElementoLinha(string Id, int X, int Y, int Comprimento, OrientacaoDaLinha Orientacao, int Espessura)
    : ElementoDoDesenho(Id, X, Y)
{
    [JsonIgnore]
    public int Largura => Orientacao == OrientacaoDaLinha.Horizontal ? Comprimento : Espessura;

    [JsonIgnore]
    public int Altura => Orientacao == OrientacaoDaLinha.Horizontal ? Espessura : Comprimento;
}

public sealed record ElementoTexto(
    string Id,
    int X,
    int Y,
    int Largura,
    int Altura,
    string Texto,
    int TamanhoFonte,
    bool Negrito = false,
    AlinhamentoDoTexto Alinhamento = AlinhamentoDoTexto.Esquerda,
    string Familia = FamiliasDeFonte.Padrao,
    bool Italico = false,
    bool Sublinhado = false,
    string Cor = CorDoDesenho.Preto) : ElementoDoDesenho(Id, X, Y);

public sealed record ElementoLogo(string Id, int X, int Y, int Largura, int Altura, DonoDoLogo Dono)
    : ElementoDoDesenho(Id, X, Y);

/// <summary>Campo impresso na geração dos cartões; nada é impresso no master.</summary>
public sealed record ElementoCampoAluno(
    string Id, int X, int Y, CampoDoCartao Campo, int Largura, int Altura, int TamanhoFonte) : ElementoDoDesenho(Id, X, Y);

/// <param name="Quantidade">Nulo = colunas × questões por coluna; só a última coluna pode ficar incompleta.</param>
public sealed record ElementoGradeDeQuestoes(
    string Id,
    int X,
    int Y,
    int Colunas,
    int QuestoesPorColuna,
    int PrimeiraQuestao,
    int Alternativas,
    int PassoAlternativa,
    int PassoQuestao,
    int PassoColuna,
    int? Quantidade = null,
    bool Numeracao = true,
    bool LetraNaBolha = false,
    bool CabecalhoDeLetras = false,
    FundoDaNumeracao FundoNumeracao = FundoDaNumeracao.Nenhum,
    string CorBolha = CorDoDesenho.Preto,
    string CorNumeracao = CorDoDesenho.Preto) : ElementoDoDesenho(Id, X, Y)
{
    [JsonIgnore]
    public int TotalDeQuestoes => Quantidade ?? Colunas * QuestoesPorColuna;
}

public sealed record FlagDoQuadro(string Nome, string Rotulo = "");

public sealed record ElementoQuadroDeFlags(
    string Id,
    int X,
    int Y,
    int PassoY,
    IReadOnlyList<FlagDoQuadro> Itens,
    int LarguraRotulo = ElementoQuadroDeFlags.LarguraRotuloPadrao,
    string CorBolha = CorDoDesenho.Preto) : ElementoDoDesenho(Id, X, Y)
{
    public const int LarguraRotuloPadrao = 500;
}

/// <summary>A quantidade de bolhas e o número por linha são os do perfil efetivo do template.</summary>
public sealed record ElementoCodigoDeficiencia(
    string Id, int X, int Y, int PassoX, int PassoY, bool Rotulos = true, string CorBolha = CorDoDesenho.Preto)
    : ElementoDoDesenho(Id, X, Y);

/// <summary>Uma imagem do repositório do template.</summary>
/// <param name="ManterProporcao">Verdadeiro: inteira e centrada na caixa; falso: esticada.</param>
public sealed record ElementoImagem(
    string Id,
    int X,
    int Y,
    int Largura,
    int Altura,
    Guid ImagemId,
    double Opacidade = 1,
    bool ManterProporcao = true) : ElementoDoDesenho(Id, X, Y)
{
    public const double OpacidadeMinima = 0.05;
}
