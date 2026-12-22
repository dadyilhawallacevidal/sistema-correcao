using System.Text.Json.Serialization;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Contracts;

public sealed record SalvarCalibracaoRequest(
    decimal? LimiarMarcada,
    decimal? LimiarDuvidoso,
    decimal? RazaoRasura,
    int? NivelTintaSolida,
    bool? DetectarMarcaForaDaBolha);

public sealed record CalibracaoValoresResponse(
    decimal? LimiarMarcada,
    decimal? LimiarDuvidoso,
    decimal? RazaoRasura,
    int? NivelTintaSolida,
    bool? DetectarMarcaForaDaBolha);

public sealed record CalibracaoEfetivaResponse(
    decimal LimiarMarcada,
    decimal LimiarDuvidoso,
    decimal RazaoRasura,
    int NivelTintaSolida,
    bool DetectarMarcaForaDaBolha);

/// <summary><paramref name="Versao"/> 0 = só padrões.</summary>
public sealed record CalibracaoResponse(int Versao, CalibracaoValoresResponse Valores, CalibracaoEfetivaResponse Efetivos);

public sealed record PosicaoRequest(CampoDoCartao? Campo, int? X, int? Y, int? Largura, int? Altura, int? TamanhoFonte);

public sealed record SalvarPosicoesRequest(IReadOnlyList<PosicaoRequest>? Posicoes);

public sealed record PosicaoResponse(
    CampoDoCartao Campo,
    int X,
    int Y,
    int Largura,
    int Altura,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TamanhoFonte);

public sealed record PosicoesResponse(IReadOnlyList<PosicaoResponse> Posicoes);
