using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Infra.Arquivos;

/// <summary>
/// Sanitização por lista de permitidos: só elementos de desenho do SVG sobrevivem, sem eventos,
/// sem referência externa e sem DTD.
/// </summary>
internal static partial class SanitizadorSvg
{
    private const int ProfundidadeMaxima = 64;

    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly XNamespace XLink = "http://www.w3.org/1999/xlink";

    private static readonly HashSet<string> ElementosPermitidos = new(StringComparer.Ordinal)
    {
        "svg", "g", "path", "rect", "circle", "ellipse", "line", "polyline", "polygon", "text", "tspan", "textPath",
        "defs", "linearGradient", "radialGradient", "stop", "clipPath", "mask", "pattern", "symbol", "use", "title",
        "desc", "style", "marker", "switch", "a", "filter", "feBlend", "feColorMatrix", "feComponentTransfer",
        "feComposite", "feConvolveMatrix", "feDiffuseLighting", "feDisplacementMap", "feDistantLight", "feDropShadow",
        "feFlood", "feFuncA", "feFuncB", "feFuncG", "feFuncR", "feGaussianBlur", "feMerge", "feMergeNode",
        "feMorphology", "feOffset", "fePointLight", "feSpecularLighting", "feSpotLight", "feTile", "feTurbulence",
    };

    /// <summary>url(...) cujo alvo não é um fragmento local.</summary>
    [GeneratedRegex(@"url\s*\(\s*(?![""']?\s*#)", RegexOptions.IgnoreCase)]
    private static partial Regex UrlExterna();

    public static bool PareceSvg(byte[] conteudo)
    {
        try
        {
            using var leitor = CriarLeitor(conteudo);
            return leitor.MoveToContent() == XmlNodeType.Element
                && leitor.LocalName == "svg"
                && (leitor.NamespaceURI.Length == 0 || leitor.NamespaceURI == Svg.NamespaceName);
        }
        catch (XmlException)
        {
            return false;
        }
    }

    public static byte[] Sanitizar(byte[] conteudo)
    {
        var documento = Carregar(conteudo);
        var raiz = documento.Root!;

        if (raiz.Attribute("viewBox") is null && (raiz.Attribute("width") is null || raiz.Attribute("height") is null))
        {
            throw Invalido("O SVG precisa de viewBox ou de width e height.");
        }

        // SVG sem namespace não é desenhado pelo navegador; adota o correto.
        if (raiz.Name.Namespace == XNamespace.None)
        {
            foreach (var elemento in raiz.DescendantsAndSelf().Where(e => e.Name.Namespace == XNamespace.None))
            {
                elemento.Name = Svg + elemento.Name.LocalName;
            }
        }

        Limpar(raiz);

        var saida = new XmlWriterSettings { Encoding = new UTF8Encoding(false), OmitXmlDeclaration = true };
        using var memoria = new MemoryStream();
        using (var escritor = XmlWriter.Create(memoria, saida))
        {
            raiz.Save(escritor);
        }

        var resultado = memoria.ToArray();
        return PareceSvg(resultado) ? resultado : throw Invalido("O SVG ficou inválido após a sanitização.");
    }

    private static XmlReader CriarLeitor(byte[] conteudo) => XmlReader.Create(
        new MemoryStream(conteudo),
        new XmlReaderSettings
        {
            // O DTD é ignorado: entidades declaradas nele passam a ser erro, sem expansão.
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            MaxCharactersInDocument = ProcessadorLogo.TamanhoMaximo,
            IgnoreProcessingInstructions = true,
            IgnoreComments = true,
        });

    private static XDocument Carregar(byte[] conteudo)
    {
        try
        {
            // Primeira passada só para limitar a profundidade antes de montar a árvore.
            using (var leitor = CriarLeitor(conteudo))
            {
                while (leitor.Read())
                {
                    if (leitor.Depth > ProfundidadeMaxima)
                    {
                        throw Invalido("O SVG tem aninhamento demais.");
                    }
                }
            }

            using var definitivo = CriarLeitor(conteudo);
            var documento = XDocument.Load(definitivo);
            documento.DocumentType?.Remove();
            return documento;
        }
        catch (XmlException)
        {
            throw Invalido("O SVG está mal formado.");
        }
    }

    private static void Limpar(XElement elemento)
    {
        LimparAtributos(elemento);

        foreach (var filho in elemento.Elements().ToList())
        {
            if (!Permitido(filho))
            {
                filho.Remove();
                continue;
            }

            Limpar(filho);
        }
    }

    private static bool Permitido(XElement elemento)
        => elemento.Name.Namespace == Svg
            && ElementosPermitidos.Contains(elemento.Name.LocalName)
            && (elemento.Name.LocalName != "style" || CssSeguro(elemento.Value));

    private static void LimparAtributos(XElement elemento)
    {
        foreach (var atributo in elemento.Attributes().ToList())
        {
            if (!AtributoSeguro(atributo))
            {
                atributo.Remove();
            }
        }
    }

    private static bool AtributoSeguro(XAttribute atributo)
    {
        if (atributo.IsNamespaceDeclaration)
        {
            return atributo.Value == Svg.NamespaceName || atributo.Value == XLink.NamespaceName;
        }

        var nome = atributo.Name.LocalName;
        var espaco = atributo.Name.Namespace;

        if (espaco != XNamespace.None && espaco != XLink && !(espaco == XNamespace.Xml && nome is "space" or "lang"))
        {
            return false;
        }

        if (nome.StartsWith("on", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var valor = atributo.Value.Trim();
        if (nome.Equals("href", StringComparison.OrdinalIgnoreCase))
        {
            return valor.StartsWith('#');
        }

        if (nome == "style")
        {
            return CssSeguro(valor);
        }

        var compacto = new string([.. valor.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c))]);
        return !compacto.Contains("javascript:", StringComparison.OrdinalIgnoreCase)
            && !compacto.Contains("data:", StringComparison.OrdinalIgnoreCase)
            && !(valor.Contains('\\') && valor.Contains('('))
            && !UrlExterna().IsMatch(valor);
    }

    /// <summary>Escapes CSS podem esconder <c>url</c>; por isso a barra invertida reprova o bloco.</summary>
    private static bool CssSeguro(string css)
        => !css.Contains('\\')
            && !css.Contains("@import", StringComparison.OrdinalIgnoreCase)
            && !css.Contains("expression", StringComparison.OrdinalIgnoreCase)
            && !css.Contains("javascript:", StringComparison.OrdinalIgnoreCase)
            && !css.Contains("data:", StringComparison.OrdinalIgnoreCase)
            && !css.Contains("image-set", StringComparison.OrdinalIgnoreCase)
            && !css.Contains("/*", StringComparison.Ordinal)
            && !UrlExterna().IsMatch(css);

    private static ErroAplicacaoException Invalido(string mensagem) => Erro.Validacao("arquivo", mensagem);
}
