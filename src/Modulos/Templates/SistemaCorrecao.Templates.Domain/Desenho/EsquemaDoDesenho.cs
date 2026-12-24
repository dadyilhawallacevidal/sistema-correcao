using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Validacao;

namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>Documento lido, ou os erros por caminho (ex.: <c>documento.elementos[3].alternativas</c>).</summary>
public sealed record ResultadoDoEsquema(DocumentoDesenho? Documento, IReadOnlyDictionary<string, string> Erros);

/// <summary>
/// Esquema do documento do desenho (contratos <c>desenho-v1</c> e <c>desenho-v2</c>): tipos (inteiros), faixas, ids e polimorfismo por
/// <c>tipo</c>. Campos desconhecidos são ignorados. O que é regra de leitura fica no <see cref="ValidadorDeDesenho"/>.
/// </summary>
public static partial class EsquemaDoDesenho
{
    public const int ElementosMaximo = 200;
    public const int CaracteresMaximo = 20_000;

    /// <summary>Teto das medidas em pontos: folgado em relação à página, só evita números absurdos.</summary>
    private const int MedidaMaxima = 10_000;

    private static readonly string[] CamposDoAluno =
        [nameof(CampoDoCartao.Nome), nameof(CampoDoCartao.Matricula), nameof(CampoDoCartao.Turma), nameof(CampoDoCartao.Unidade)];

    /// <summary>Opções de leitura e gravação do documento (o <c>jsonb</c> do PostgreSQL reordena as chaves).</summary>
    /// <remarks>
    /// As chaves diferenciam maiúsculas, como o conferidor: com o padrão da web, <c>"Quantidade"</c> passaria sem
    /// conferência e valeria na leitura.
    /// </remarks>
    public static JsonSerializerOptions Opcoes { get; } = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        AllowDuplicateProperties = false,
        AllowOutOfOrderMetadataProperties = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serializar(DocumentoDesenho documento) => JsonSerializer.Serialize(documento, Opcoes);

    /// <summary>Lê um documento já conferido (o gravado pelo sistema).</summary>
    public static DocumentoDesenho Desserializar(string json)
        => Completar(JsonSerializer.Deserialize<DocumentoDesenho>(json, Opcoes)
            ?? throw new InvalidDataException("O documento do desenho está vazio."));

    /// <summary>Confere o documento recebido e, sem erros, o devolve tipado.</summary>
    public static ResultadoDoEsquema Ler(JsonElement documento)
    {
        var leitor = new Leitor();
        try
        {
            leitor.Documento(documento);
            return leitor.Erros.Count > 0
                ? new ResultadoDoEsquema(null, leitor.Erros)
                : new ResultadoDoEsquema(Completar(Interpretar(documento)), leitor.Erros);
        }
        // Chave ou "tipo" repetidos, "$id"/"$ref" e texto com metade de um par substituto: só o leitor de JSON os vê.
        catch (Exception erro) when (erro is JsonException or InvalidOperationException or ArgumentException)
        {
            leitor.Erros["documento"] = "O documento não é um desenho válido: há chaves repetidas ou texto inválido.";
            return new ResultadoDoEsquema(null, leitor.Erros);
        }
    }

    /// <summary>
    /// Deserializa sem os campos que o tipo do fundo ignora: o contrato manda ignorá-los, ainda que o valor não seja
    /// legível (<c>"imagemId": ""</c> num fundo em cor).
    /// </summary>
    private static DocumentoDesenho Interpretar(JsonElement documento)
    {
        if (documento.GetProperty("pagina").TryGetProperty("fundo", out var fundo) && fundo.ValueKind == JsonValueKind.Object)
        {
            string[] ignorados = fundo.GetProperty("tipo").GetString() switch
            {
                "imagem" => ["cor"],
                "cor" => ["imagemId", "opacidade"],
                _ => ["cor", "imagemId", "opacidade"],
            };
            if (ignorados.Any(nome => fundo.TryGetProperty(nome, out _)))
            {
                var copia = JsonNode.Parse(
                    documento.GetRawText(), documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })!;
                var alvo = copia["pagina"]!["fundo"]!.AsObject();
                foreach (var nome in ignorados)
                {
                    alvo.Remove(nome);
                }

                return copia.Deserialize<DocumentoDesenho>(Opcoes)!;
            }
        }

        return documento.Deserialize<DocumentoDesenho>(Opcoes)!;
    }

    /// <summary>Promove a versão 1, normaliza o que o contrato manda e descarta o que não vale para o tipo do fundo.</summary>
    private static DocumentoDesenho Completar(DocumentoDesenho documento)
        => documento with
        {
            VersaoEsquema = DocumentoDesenho.VersaoAtual,
            Bolha = documento.Bolha ?? new BolhaDoDesenho(),
            Pagina = documento.Pagina with { Fundo = Normalizar(documento.Pagina.Fundo) },
            Elementos = [.. documento.Elementos.Select(Normalizar)],
        };

    private static FundoDaPagina? Normalizar(FundoDaPagina? fundo) => fundo?.Tipo switch
    {
        TipoDeFundo.Cor => new FundoDaPagina(TipoDeFundo.Cor, fundo.Cor?.ToLowerInvariant()),
        TipoDeFundo.Imagem => new FundoDaPagina(
            TipoDeFundo.Imagem, ImagemId: fundo.ImagemId, Opacidade: fundo.Opacidade ?? FundoDaPagina.OpacidadePadrao),
        _ => null,
    };

    private static ElementoDoDesenho Normalizar(ElementoDoDesenho elemento) => elemento switch
    {
        ElementoTexto t => t with { Cor = t.Cor.ToLowerInvariant() },
        ElementoCaixaDeTexto c => c with { Cor = c.Cor.ToLowerInvariant() },
        ElementoGradeDeQuestoes g => g with
        {
            CorBolha = g.CorBolha.ToLowerInvariant(),
            CorNumeracao = g.CorNumeracao.ToLowerInvariant(),
        },
        ElementoQuadroDeFlags q => q with { CorBolha = q.CorBolha.ToLowerInvariant() },
        ElementoCodigoDeficiencia c => c with { CorBolha = c.CorBolha.ToLowerInvariant() },
        _ => elemento,
    };

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{1,40}\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex FormatoDoId();

    [GeneratedRegex(@"\A#[0-9a-fA-F]{6}\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex FormatoDaCor();

    private sealed class Leitor
    {
        public Dictionary<string, string> Erros { get; } = [];

        private int _caracteres;

        public void Documento(JsonElement documento)
        {
            const string caminho = "documento";
            if (!Objeto(documento, caminho))
            {
                return;
            }

            Inteiro(documento, caminho, "versaoEsquema", DocumentoDesenho.VersaoMinima, DocumentoDesenho.VersaoAtual);
            if (Propriedade(documento, caminho, "pagina", out var pagina) && Objeto(pagina, $"{caminho}.pagina"))
            {
                var largura = DocumentoDesenho.PaginaA4.Largura;
                var altura = DocumentoDesenho.PaginaA4.Altura;
                Inteiro(pagina, $"{caminho}.pagina", "largura", largura, largura);
                Inteiro(pagina, $"{caminho}.pagina", "altura", altura, altura);
                Fundo(pagina, $"{caminho}.pagina.fundo");
                Marca(pagina, $"{caminho}.pagina.marcaDagua");
            }

            if (documento.TryGetProperty("bolha", out var bolha))
            {
                Bolha(bolha, $"{caminho}.bolha");
            }

            Elementos(documento, caminho);
        }

        private void Bolha(JsonElement bolha, string caminho)
        {
            if (!Objeto(bolha, caminho))
            {
                return;
            }

            var raio = InteiroOpcional(bolha, caminho, "raio", BolhaDoDesenho.RaioMinimo, BolhaDoDesenho.RaioMaximo)
                ?? BolhaDoDesenho.RaioPadrao;
            var espessura = InteiroOpcional(bolha, caminho, "espessura", 1, MedidaMaxima) ?? BolhaDoDesenho.EspessuraPadrao;
            var proporcao = (double)espessura / raio;
            if (proporcao is < BolhaDoDesenho.ProporcaoMinima or > BolhaDoDesenho.ProporcaoMaxima)
            {
                Erros.TryAdd($"{caminho}.espessura", "A espessura deve ficar entre 6% e 25% do raio.");
            }
        }

        private void Fundo(JsonElement pagina, string caminho)
        {
            if (!pagina.TryGetProperty("fundo", out var fundo) || fundo.ValueKind == JsonValueKind.Null
                || !Objeto(fundo, caminho) || !Propriedade(fundo, caminho, "tipo", out var tipo))
            {
                return;
            }

            Opcao(fundo, caminho, "tipo", ["nenhum", "cor", "imagem"], obrigatorio: true);
            var valor = tipo.ValueKind == JsonValueKind.String ? tipo.GetString() : null;
            if (valor == "cor")
            {
                Cor(fundo, caminho, "cor", obrigatorio: true);
            }
            if (valor == "imagem")
            {
                IdDeImagem(fundo, caminho);
                Decimal(fundo, caminho, "opacidade", 0, FundoDaPagina.OpacidadeMaxima);
            }
        }

        private void Marca(JsonElement pagina, string caminho)
        {
            if (!pagina.TryGetProperty("marcaDagua", out var marca) || marca.ValueKind == JsonValueKind.Null
                || !Objeto(marca, caminho))
            {
                return;
            }

            IdDeImagem(marca, caminho);
            Decimal(marca, caminho, "opacidade", MarcaDagua.OpacidadeMinima, MarcaDagua.OpacidadeMaxima);
            InteiroOpcional(marca, caminho, "escala", MarcaDagua.EscalaMinima, MarcaDagua.EscalaMaxima);
            InteiroOpcional(marca, caminho, "rotacao", -MarcaDagua.RotacaoMaxima, MarcaDagua.RotacaoMaxima);
            if (marca.TryGetProperty("centro", out var centro) && centro.ValueKind != JsonValueKind.Null
                && Objeto(centro, $"{caminho}.centro"))
            {
                Inteiro(centro, $"{caminho}.centro", "x", 0, DocumentoDesenho.PaginaA4.Largura);
                Inteiro(centro, $"{caminho}.centro", "y", 0, DocumentoDesenho.PaginaA4.Altura);
            }
        }

        private void IdDeImagem(JsonElement objeto, string caminho)
        {
            if (Propriedade(objeto, caminho, "imagemId", out var valor)
                && (valor.ValueKind != JsonValueKind.String || !Guid.TryParseExact(valor.GetString(), "D", out _)))
            {
                Erros[$"{caminho}.imagemId"] = "Informe o identificador de uma imagem do template.";
            }
        }

        private void Cor(JsonElement objeto, string caminho, string nome, bool obrigatorio)
        {
            if (!obrigatorio && !objeto.TryGetProperty(nome, out _))
            {
                return;
            }

            if (Propriedade(objeto, caminho, nome, out var valor)
                && (valor.ValueKind != JsonValueKind.String || !FormatoDaCor().IsMatch(valor.GetString()!)))
            {
                Erros[$"{caminho}.{nome}"] = "Use uma cor no formato #rrggbb.";
            }
        }

        /// <summary>Número decimal opcional com até duas casas.</summary>
        private void Decimal(JsonElement objeto, string caminho, string nome, double minimo, double maximo)
        {
            if (!objeto.TryGetProperty(nome, out var valor))
            {
                return;
            }

            if (valor.ValueKind != JsonValueKind.Number || !valor.TryGetDecimal(out var numero)
                || decimal.Round(numero, 2) != numero || numero < (decimal)minimo || numero > (decimal)maximo)
            {
                Erros[$"{caminho}.{nome}"] = string.Create(
                    CultureInfo.InvariantCulture, $"Use um valor de {minimo} a {maximo}, com até 2 casas.");
            }
        }

        private void Elementos(JsonElement documento, string caminho)
        {
            var chave = $"{caminho}.elementos";
            if (!Propriedade(documento, caminho, "elementos", out var elementos) || !Lista(elementos, chave))
            {
                return;
            }

            if (elementos.GetArrayLength() > ElementosMaximo)
            {
                Erros[chave] = $"No máximo {ElementosMaximo} componentes.";
                return;
            }

            HashSet<string> ids = new(StringComparer.Ordinal);
            var i = 0;
            foreach (var elemento in elementos.EnumerateArray())
            {
                Elemento(elemento, $"{chave}[{i++}]", ids);
            }

            if (_caracteres > CaracteresMaximo)
            {
                Erros[chave] = $"Os textos e rótulos passam de {CaracteresMaximo} caracteres.";
            }
        }

        private void Elemento(JsonElement elemento, string caminho, HashSet<string> ids)
        {
            if (!Objeto(elemento, caminho))
            {
                return;
            }

            if (Texto(elemento, caminho, "id", 1, 40) is { } id)
            {
                if (!FormatoDoId().IsMatch(id))
                {
                    Erros[$"{caminho}.id"] = "Use de 1 a 40 letras, números, _ ou -.";
                }
                else if (!ids.Add(id))
                {
                    Erros[$"{caminho}.id"] = "Id repetido.";
                }
            }

            Inteiro(elemento, caminho, "x", -MedidaMaxima, MedidaMaxima);
            Inteiro(elemento, caminho, "y", -MedidaMaxima, MedidaMaxima);
            switch (Texto(elemento, caminho, "tipo", 1, 40))
            {
                case "Qr":
                    Tamanho(elemento, caminho, 300, 1200);
                    break;
                case "Retangulo":
                    Tamanho(elemento, caminho, 8, MedidaMaxima);
                    Inteiro(elemento, caminho, "espessura", 1, 40);
                    Opcao(elemento, caminho, "preenchimento", ["nenhum", "cinza"], obrigatorio: false);
                    break;
                case "CaixaDeTexto":
                    Tamanho(elemento, caminho, 1, MedidaMaxima);
                    Inteiro(elemento, caminho, "espessura", 0, 40);
                    Bloco(elemento, caminho, minimo: 0);
                    break;
                case "Linha":
                    Inteiro(elemento, caminho, "comprimento", 8, MedidaMaxima);
                    Inteiro(elemento, caminho, "espessura", 1, 40);
                    Opcao(elemento, caminho, "orientacao", ["horizontal", "vertical"], obrigatorio: true);
                    break;
                case "Texto":
                    Tamanho(elemento, caminho, 1, MedidaMaxima);
                    Bloco(elemento, caminho, minimo: 1);
                    break;
                case "Logo":
                    Tamanho(elemento, caminho, 1, MedidaMaxima);
                    Opcao(elemento, caminho, "dono", [nameof(DonoDoLogo.Cliente), nameof(DonoDoLogo.Empresa)], obrigatorio: true);
                    break;
                case "Imagem":
                    Tamanho(elemento, caminho, 1, MedidaMaxima);
                    IdDeImagem(elemento, caminho);
                    Decimal(elemento, caminho, "opacidade", ElementoImagem.OpacidadeMinima, 1);
                    Logico(elemento, caminho, "manterProporcao");
                    break;
                case "CampoAluno":
                    Tamanho(elemento, caminho, 1, MedidaMaxima);
                    Inteiro(elemento, caminho, "tamanhoFonte", 6, 24);
                    Opcao(elemento, caminho, "campo", CamposDoAluno, obrigatorio: true);
                    break;
                case "GradeDeQuestoes":
                    Grade(elemento, caminho);
                    break;
                case "QuadroDeFlags":
                    QuadroDeFlags(elemento, caminho);
                    break;
                case "CodigoDeficiencia":
                    Inteiro(elemento, caminho, "passoX", 0, MedidaMaxima);
                    Inteiro(elemento, caminho, "passoY", 0, MedidaMaxima);
                    Logico(elemento, caminho, "rotulos");
                    Cor(elemento, caminho, "corBolha", obrigatorio: false);
                    break;
                case { }:
                    Erros[$"{caminho}.tipo"] = "Tipo de componente desconhecido.";
                    break;
            }
        }

        private void Grade(JsonElement grade, string caminho)
        {
            var colunas = Inteiro(grade, caminho, "colunas", 1, 10);
            var linhas = Inteiro(grade, caminho, "questoesPorColuna", 1, 100);
            Inteiro(grade, caminho, "primeiraQuestao", 1, RegrasTemplate.QuestoesMaximo);
            Inteiro(grade, caminho, "alternativas", RegrasTemplate.AlternativasMinimo, RegrasTemplate.AlternativasMaximo);
            Inteiro(grade, caminho, "passoAlternativa", 0, MedidaMaxima);
            Inteiro(grade, caminho, "passoQuestao", 0, MedidaMaxima);
            Inteiro(grade, caminho, "passoColuna", 0, MedidaMaxima);
            Logico(grade, caminho, "numeracao");
            Logico(grade, caminho, "letraNaBolha");
            Logico(grade, caminho, "cabecalhoDeLetras");
            Opcao(grade, caminho, "fundoNumeracao", ["nenhum", "cinza"], obrigatorio: false);
            Cor(grade, caminho, "corBolha", obrigatorio: false);
            Cor(grade, caminho, "corNumeracao", obrigatorio: false);

            if (grade.TryGetProperty("quantidade", out var valor) && valor.ValueKind != JsonValueKind.Null
                && Inteiro(grade, caminho, "quantidade", 1, 1000) is { } quantidade
                && colunas is { } c && linhas is { } l
                && (quantidade <= (c - 1) * l || quantidade > c * l))
            {
                Erros[$"{caminho}.quantidade"] = "Só a última coluna pode ficar incompleta.";
            }
        }

        private void QuadroDeFlags(JsonElement quadro, string caminho)
        {
            Inteiro(quadro, caminho, "passoY", 0, MedidaMaxima);
            InteiroOpcional(quadro, caminho, "larguraRotulo", 1, MedidaMaxima);
            Cor(quadro, caminho, "corBolha", obrigatorio: false);
            var chave = $"{caminho}.itens";
            if (!Propriedade(quadro, caminho, "itens", out var itens) || !Lista(itens, chave))
            {
                return;
            }

            if (itens.GetArrayLength() is < 1 or > PerfilDeVersao.FlagsMaximo)
            {
                Erros[chave] = $"De 1 a {PerfilDeVersao.FlagsMaximo} itens.";
                return;
            }

            var i = 0;
            foreach (var item in itens.EnumerateArray())
            {
                var atual = $"{chave}[{i++}]";
                if (Objeto(item, atual))
                {
                    Texto(item, atual, "nome", 1, 60);
                    if (item.TryGetProperty("rotulo", out _) && Texto(item, atual, "rotulo", 0, 60) is { } rotulo)
                    {
                        _caracteres += rotulo.Length;
                    }
                }
            }
        }

        private void Bloco(JsonElement elemento, string caminho, int minimo)
        {
            if (Texto(elemento, caminho, "texto", minimo, 2000) is { } texto)
            {
                _caracteres += texto.Length;
            }

            Inteiro(elemento, caminho, "tamanhoFonte", 6, 72);
            Logico(elemento, caminho, "negrito");
            Logico(elemento, caminho, "italico");
            Logico(elemento, caminho, "sublinhado");
            Opcao(elemento, caminho, "familia", [.. FamiliasDeFonte.Todas], obrigatorio: false);
            Cor(elemento, caminho, "cor", obrigatorio: false);
            Opcao(elemento, caminho, "alinhamento", ["esquerda", "centro", "direita"], obrigatorio: false);
        }

        private void Tamanho(JsonElement elemento, string caminho, int minimo, int maximo)
        {
            Inteiro(elemento, caminho, "largura", minimo, maximo);
            Inteiro(elemento, caminho, "altura", minimo, maximo);
        }

        private bool Objeto(JsonElement valor, string caminho) => Tipo(valor, caminho, JsonValueKind.Object, "Informe um objeto.");

        private bool Lista(JsonElement valor, string caminho) => Tipo(valor, caminho, JsonValueKind.Array, "Informe uma lista.");

        private bool Tipo(JsonElement valor, string caminho, JsonValueKind esperado, string mensagem)
        {
            if (valor.ValueKind == esperado)
            {
                return true;
            }

            Erros[caminho] = mensagem;
            return false;
        }

        private bool Propriedade(JsonElement objeto, string caminho, string nome, out JsonElement valor)
        {
            if (objeto.TryGetProperty(nome, out valor) && valor.ValueKind != JsonValueKind.Null)
            {
                return true;
            }

            Erros[$"{caminho}.{nome}"] = "Obrigatório.";
            return false;
        }

        private int? Inteiro(JsonElement objeto, string caminho, string nome, int minimo, int maximo)
            => Propriedade(objeto, caminho, nome, out var valor) ? Numero(valor, $"{caminho}.{nome}", minimo, maximo) : null;

        private int? InteiroOpcional(JsonElement objeto, string caminho, string nome, int minimo, int maximo)
            => objeto.TryGetProperty(nome, out var valor) ? Numero(valor, $"{caminho}.{nome}", minimo, maximo) : null;

        private int? Numero(JsonElement valor, string caminho, int minimo, int maximo)
        {
            if (valor.ValueKind != JsonValueKind.Number || !valor.TryGetInt32(out var numero))
            {
                Erros[caminho] = "Informe um número inteiro.";
                return null;
            }

            if (numero < minimo || numero > maximo)
            {
                Erros[caminho] = minimo == maximo ? $"Deve ser {minimo}." : $"Use um valor de {minimo} a {maximo}.";
                return null;
            }

            return numero;
        }

        private string? Texto(JsonElement objeto, string caminho, string nome, int minimo, int maximo)
        {
            if (!Propriedade(objeto, caminho, nome, out var valor))
            {
                return null;
            }

            if (valor.ValueKind != JsonValueKind.String || valor.GetString() is not { } texto
                || texto.Length < minimo || texto.Length > maximo)
            {
                Erros[$"{caminho}.{nome}"] = $"Informe um texto de {minimo} a {maximo} caracteres.";
                return null;
            }

            // O jsonb do PostgreSQL recusa o caractere nulo, e os demais controles não se imprimem.
            if (texto.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            {
                Erros[$"{caminho}.{nome}"] = "O texto tem caracteres de controle.";
                return null;
            }

            return texto;
        }

        private void Logico(JsonElement objeto, string caminho, string nome)
        {
            if (objeto.TryGetProperty(nome, out var valor) && valor.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                Erros[$"{caminho}.{nome}"] = "Informe verdadeiro ou falso.";
            }
        }

        private void Opcao(JsonElement objeto, string caminho, string nome, string[] opcoes, bool obrigatorio)
        {
            if (!obrigatorio && !objeto.TryGetProperty(nome, out _))
            {
                return;
            }

            if (Propriedade(objeto, caminho, nome, out var valor)
                && (valor.ValueKind != JsonValueKind.String || !opcoes.Contains(valor.GetString(), StringComparer.Ordinal)))
            {
                Erros[$"{caminho}.{nome}"] = $"Use um de: {string.Join(", ", opcoes)}.";
            }
        }
    }
}
