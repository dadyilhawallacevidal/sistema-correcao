using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>Tira ou troca as imagens que um documento referencia (fundo, marca d'água e componentes).</summary>
public static class ImagensDoDocumentoHelper
{
    public static DocumentoDesenho Remover(DocumentoDesenho documento, IReadOnlySet<Guid> imagemIds)
    {
        if (imagemIds.Count == 0)
        {
            return documento;
        }

        var pagina = documento.Pagina;
        return documento with
        {
            Pagina = pagina with
            {
                Fundo = pagina.Fundo is { ImagemId: { } fundo } && imagemIds.Contains(fundo) ? null : pagina.Fundo,
                MarcaDagua = pagina.MarcaDagua is { } marca && imagemIds.Contains(marca.ImagemId) ? null : pagina.MarcaDagua,
            },
            Elementos = [.. documento.Elementos.Where(e => e is not ElementoImagem i || !imagemIds.Contains(i.ImagemId))],
        };
    }

    public static DocumentoDesenho Trocar(DocumentoDesenho documento, IReadOnlyDictionary<Guid, Guid> ids)
    {
        if (ids.Count == 0)
        {
            return documento;
        }

        var pagina = documento.Pagina;
        return documento with
        {
            Pagina = pagina with
            {
                Fundo = pagina.Fundo is { ImagemId: { } fundo } atual && ids.TryGetValue(fundo, out var novoFundo)
                    ? atual with { ImagemId = novoFundo }
                    : pagina.Fundo,
                MarcaDagua = pagina.MarcaDagua is { } marca && ids.TryGetValue(marca.ImagemId, out var novaMarca)
                    ? marca with { ImagemId = novaMarca }
                    : pagina.MarcaDagua,
            },
            Elementos =
            [
                .. documento.Elementos.Select(e => e is ElementoImagem i && ids.TryGetValue(i.ImagemId, out var novo)
                    ? i with { ImagemId = novo }
                    : e),
            ],
        };
    }

    /// <summary>Troca o rótulo padrão das flags pelo lido do master.</summary>
    public static DocumentoDesenho Rotular(DocumentoDesenho documento, IReadOnlyDictionary<string, string>? rotulos)
        => rotulos is not { Count: > 0 }
            ? documento
            : documento with
            {
                Elementos =
                [
                    .. documento.Elementos.Select(e => e is ElementoQuadroDeFlags q
                        ? q with { Itens = [.. q.Itens.Select(i => i with { Rotulo = rotulos.GetValueOrDefault(i.Nome, i.Rotulo) })] }
                        : e),
                ],
            };

    /// <summary>Aplica aos componentes de bolhas a aparência lida no master (hotfix 0.4.1).</summary>
    public static DocumentoDesenho Estilizar(
        DocumentoDesenho documento, IReadOnlyDictionary<string, EstiloRecuperado>? estilos)
        => estilos is not { Count: > 0 }
            ? documento
            : documento with
            {
                Elementos = [.. documento.Elementos.Select(e => estilos.TryGetValue(e.Id, out var estilo)
                    ? Com(e, estilo)
                    : e)],
            };

    private static ElementoDoDesenho Com(ElementoDoDesenho elemento, EstiloRecuperado estilo) => elemento switch
    {
        ElementoGradeDeQuestoes g => g with
        {
            CorBolha = estilo.CorBolha,
            CorNumeracao = estilo.CorNumeracao,
            LetraNaBolha = estilo.LetraNaBolha,
            FundoNumeracao = estilo.FundoCinza ? FundoDaNumeracao.Cinza : FundoDaNumeracao.Nenhum,
        },
        ElementoQuadroDeFlags q => q with { CorBolha = estilo.CorBolha },
        ElementoCodigoDeficiencia c => c with { CorBolha = estilo.CorBolha },
        _ => elemento,
    };
}
