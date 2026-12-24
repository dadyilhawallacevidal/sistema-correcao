using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Domain;

/// <summary>
/// Uma imagem do repositório de um template (<c>template_imagem</c>). O arquivo PNG fica no armazenamento, na chave
/// derivada do <see cref="ImagemId"/>; a linha guarda o que a contagem, a lista e os limites precisam.
/// </summary>
public sealed class ImagemDeTemplate : EntidadeDeTenant
{
    /// <summary>Linhas por template.</summary>
    public const int Maximo = 20;

    /// <summary>Lado maior do PNG guardado: a largura do master.</summary>
    public const int LadoMaximo = RegrasTemplate.LarguraNormalizada;

    private ImagemDeTemplate()
    {
    }

    /// <param name="imagemId">Identifica a imagem no documento do desenho; acompanha o desenho nas cópias.</param>
    /// <param name="recuperada">Recorte criado por uma importação.</param>
    public ImagemDeTemplate(long templateId, Guid imagemId, int largura, int altura, long bytes, bool recuperada = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(largura, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(largura, LadoMaximo);
        ArgumentOutOfRangeException.ThrowIfLessThan(altura, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(altura, LadoMaximo);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bytes);
        TemplateId = templateId;
        ImagemId = imagemId;
        Largura = largura;
        Altura = altura;
        Bytes = bytes;
        Recuperada = recuperada;
    }

    public long TemplateId { get; private set; }

    public Guid ImagemId { get; private set; }

    public int Largura { get; private set; }

    public int Altura { get; private set; }

    public long Bytes { get; private set; }

    public bool Recuperada { get; private set; }
}
