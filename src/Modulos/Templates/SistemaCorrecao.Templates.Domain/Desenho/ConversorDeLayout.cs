using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>
/// Converte a geometria de um layout existente num desenho editável, de melhor esforço (research R9): infere as grades,
/// os quadros de flags e o código, com cada bolha a no máximo <see cref="Tolerancia"/> pontos da original. Acrescenta a
/// moldura e a linha do desenho novo do editor, para o alinhamento da leitura; não cria textos nem logos.
/// </summary>
public static class ConversorDeLayout
{
    /// <summary>Distância máxima entre a bolha reconstruída e a original.</summary>
    public const double Tolerancia = 2;

    private const int Espessura = 3;
    private const int QrMinimo = 300;
    private const int QrMaximo = 1200;
    private const int ItensPorQuadro = 8;
    private const int PassoDoRotulo = 20;
    private const int LarguraMinimaDoRotulo = 60;

    // As mesmas medidas do desenho novo do editor (desenho-novo.ts): moldura a 10 mm da borda e linha sob o cabeçalho.
    private const int Margem = 118;
    private const int EspessuraDaEstrutura = 4;
    private const int LinhaDoCabecalho = 800;

    private static readonly Dictionary<string, string> Rotulos = new(StringComparer.Ordinal)
    {
        ["ausente"] = "Ausente",
        ["deficiente"] = "Deficiente",
        ["abandono"] = "Abandono",
        ["transferido"] = "Transferido",
        ["presenteNaoRespondeu"] = "Presente, não respondeu",
        ["respondeuNaoCartao"] = "Respondeu fora do cartão",
        ["professorTransferido"] = "Professor transferido",
        ["laudadoNaoRealizou"] = "Laudado, não realizou",
        ["laudadoRealizou"] = "Laudado, realizou",
    };

    /// <param name="geometria">No espaço do master (2480 de largura), com a região do QR do layout.</param>
    /// <param name="posicoes">As gravadas no template de origem; valem só para os campos do aluno.</param>
    /// <param name="estrutura">
    /// Falso omite a moldura e a linha: a importação que recupera conteúdo só as acrescenta se nada estrutural vier
    /// (<see cref="EstruturaDeAlinhamento"/>).
    /// </param>
    public static DocumentoDesenho Converter(
        GeometriaGerada geometria, IReadOnlyList<Posicao> posicoes, bool estrutura = true)
    {
        var raio = Math.Clamp(Arredondar(geometria.RaioBolha), BolhaDoDesenho.RaioMinimo, BolhaDoDesenho.RaioMaximo);
        var qr = geometria.Qr;
        var regiao = new Area(qr.X, qr.Y, Math.Clamp(qr.Largura, QrMinimo, QrMaximo), Math.Clamp(qr.Altura, QrMinimo, QrMaximo));
        var bolhas = geometria.Circulos().Select(c => (c.X, c.Y)).ToList();

        List<ElementoDoDesenho> elementos = [new ElementoQr("qr", regiao.X, regiao.Y, regiao.Largura, regiao.Altura)];
        elementos.AddRange(CamposDoAluno(posicoes));
        elementos.AddRange(Grades(geometria.Questoes, raio).Select(g => SemNumeroSobreBolha(g, raio, bolhas, regiao)));
        elementos.AddRange(Quadros(geometria.Flags, raio).Select(q => SemRotuloSobreBolha(q, raio, bolhas, regiao)));
        if (geometria.Codigo.Count > 0)
        {
            elementos.Add(Codigo(geometria.Codigo, raio));
        }

        if (estrutura)
        {
            elementos.AddRange(Estrutura(raio, bolhas, regiao));
        }

        return new DocumentoDesenho(
            DocumentoDesenho.VersaoAtual, DocumentoDesenho.PaginaA4, new BolhaDoDesenho(raio, Espessura), elementos);
    }

    /// <summary>A moldura e a linha que caibam na geometria, para acrescentar depois da conversão.</summary>
    public static IReadOnlyList<ElementoDoDesenho> EstruturaDeAlinhamento(GeometriaGerada geometria, int raio)
    {
        var qr = geometria.Qr;
        var regiao = new Area(qr.X, qr.Y, Math.Clamp(qr.Largura, QrMinimo, QrMaximo), Math.Clamp(qr.Altura, QrMinimo, QrMaximo));
        return [.. Estrutura(raio, [.. geometria.Circulos().Select(c => (c.X, c.Y))], regiao)];
    }

    /// <summary>
    /// A moldura e a linha, cada uma só se não invadir bolha nem a região do QR. Sem nenhuma, a versão gerada recebe o
    /// aviso <c>alinhamento-fraco</c> e o usuário acrescenta a estrutura no editor.
    /// </summary>
    private static IEnumerable<ElementoDoDesenho> Estrutura(
        int raio, IReadOnlyList<(double X, double Y)> bolhas, Area qr)
    {
        var pagina = DocumentoDesenho.PaginaA4;
        var largura = pagina.Largura - (2 * Margem);
        var moldura = new ElementoRetangulo(
            "moldura", Margem, Margem, largura, pagina.Altura - (2 * Margem), EspessuraDaEstrutura);
        var contorno = CaixasDeTinta.Contorno(
            new Area(moldura.X, moldura.Y, moldura.Largura, moldura.Altura), moldura.Espessura);
        if (!contorno.Any(faixa => Invade(faixa, raio, bolhas, qr)))
        {
            yield return moldura;
        }

        var linha = new ElementoLinha(
            "linha", Margem, LinhaDoCabecalho, largura, OrientacaoDaLinha.Horizontal, EspessuraDaEstrutura);
        if (!Invade(Caixa.Da(new Area(linha.X, linha.Y, linha.Largura, linha.Altura)), raio, bolhas, qr))
        {
            yield return linha;
        }
    }

    private static IEnumerable<ElementoDoDesenho> CamposDoAluno(IReadOnlyList<Posicao> posicoes)
        => RegrasPosicao.Completar(posicoes, null)
            .Where(p => p.Campo != CampoDoCartao.Qr)
            .Select(p => new ElementoCampoAluno(
                p.Campo.ToString().ToLowerInvariant(),
                p.Area.X,
                p.Area.Y,
                p.Campo,
                p.Area.Largura,
                p.Area.Altura,
                Math.Clamp(p.TamanhoFonte ?? RegrasPosicao.FonteDoTexto, RegrasPosicao.FonteMinima, RegrasPosicao.FonteMaxima)));

    /// <summary>
    /// Primeiro os segmentos de coluna (questões seguidas, mesma quantidade de alternativas e passo constante); depois,
    /// os segmentos vizinhos que formam colunas de uma mesma grade.
    /// </summary>
    private static IEnumerable<ElementoGradeDeQuestoes> Grades(IReadOnlyList<QuestaoGerada> questoes, int raio)
    {
        List<List<QuestaoGerada>> segmentos = [];
        foreach (var questao in questoes.OrderBy(q => q.Numero))
        {
            if (segmentos.Count > 0 && Continua(segmentos[^1][^1], questao, raio)
                && Ajustar([[.. segmentos[^1], questao]], raio) is not null)
            {
                segmentos[^1].Add(questao);
            }
            else
            {
                segmentos.Add([questao]);
            }
        }

        var grades = 0;
        for (var i = 0; i < segmentos.Count;)
        {
            List<List<QuestaoGerada>> colunas = [segmentos[i++]];
            var grade = Ajustar(colunas, raio) ?? Isolada(colunas[0], raio);
            while (i < segmentos.Count && NovaColuna(colunas, segmentos[i])
                && Ajustar([.. colunas, segmentos[i]], raio) is { } maior)
            {
                colunas.Add(segmentos[i++]);
                grade = maior;
            }

            yield return grade with { Id = $"g{++grades}" };
        }
    }

    private static bool Continua(QuestaoGerada anterior, QuestaoGerada questao, int raio)
        => questao.Numero == anterior.Numero + 1
            && questao.Alternativas.Count == anterior.Alternativas.Count
            && questao.Alternativas[0].Y > anterior.Alternativas[0].Y + raio;

    private static bool NovaColuna(IReadOnlyList<List<QuestaoGerada>> colunas, List<QuestaoGerada> segmento)
        => colunas[^1].Count == colunas[0].Count
            && segmento.Count <= colunas[0].Count
            && segmento[0].Numero == colunas[^1][^1].Numero + 1
            && segmento[0].Alternativas.Count == colunas[0][0].Alternativas.Count
            && segmento[0].Alternativas[0].X > colunas[^1][0].Alternativas[0].X;

    /// <summary>A grade de passos inteiros que reproduz as colunas dentro da tolerância; nulo se não há.</summary>
    private static ElementoGradeDeQuestoes? Ajustar(IReadOnlyList<IReadOnlyList<QuestaoGerada>> colunas, int raio)
    {
        var pontos = colunas
            .SelectMany((coluna, c) => coluna.SelectMany((questao, l) =>
                questao.Alternativas.Select((b, a) => (C: c, L: l, A: a, b.X, b.Y))))
            .ToList();
        var alternativas = colunas[0][0].Alternativas.Count;
        var linhas = colunas[0].Count;

        var passosY = linhas > 1 ? Vizinhos(Inclinacao(pontos.Select(p => ((double)p.L, p.Y)))) : [3 * raio];
        var passosX = Vizinhos(Inclinacao(pontos.GroupBy(p => (p.C, p.L)).SelectMany(g =>
        {
            var (a, x) = (g.Average(p => p.A), g.Average(p => p.X));
            return g.Select(p => (p.A - a, p.X - x));
        })));

        var (passoY, y0) = Melhor(passosY, passo => pontos.Select(p => p.Y - (p.L * passo)));
        var melhor = passosX
            .SelectMany(pa => (colunas.Count > 1
                    ? Vizinhos(Inclinacao(pontos.Select(p => ((double)p.C, p.X - (p.A * pa)))))
                    : [(alternativas * pa) + (4 * raio)])
                .Select(pc => (Alternativa: pa, Coluna: pc, Residuos: pontos.Select(p => p.X - (p.C * pc) - (p.A * pa)))))
            .MinBy(t => t.Residuos.Max() - t.Residuos.Min());
        var x0 = Meio(melhor.Residuos);

        if (passoY <= 0 || melhor.Alternativa <= 0 || melhor.Coluna <= 0
            || pontos.Any(p => Distancia(
                x0 + (p.C * melhor.Coluna) + (p.A * melhor.Alternativa), y0 + (p.L * passoY), p.X, p.Y) > Tolerancia))
        {
            return null;
        }

        return Grade(colunas, x0, y0, melhor.Alternativa, passoY, melhor.Coluna);
    }

    /// <summary>Último recurso (questão com bolhas irregulares): uma questão só, com o passo médio.</summary>
    private static ElementoGradeDeQuestoes Isolada(IReadOnlyList<QuestaoGerada> coluna, int raio)
    {
        var bolhas = coluna[0].Alternativas;
        var passo = bolhas.Count > 1 ? Arredondar((bolhas[^1].X - bolhas[0].X) / (bolhas.Count - 1)) : 3 * raio;
        return Grade([coluna], Arredondar(bolhas[0].X), Arredondar(bolhas[0].Y), passo, 3 * raio, bolhas.Count * passo);
    }

    private static ElementoGradeDeQuestoes Grade(
        IReadOnlyList<IReadOnlyList<QuestaoGerada>> colunas, int x, int y, int passoAlternativa, int passoQuestao,
        int passoColuna)
    {
        var porColuna = colunas[0].Count;
        var total = colunas.Sum(c => c.Count);
        return new ElementoGradeDeQuestoes(
            "g",
            x,
            y,
            colunas.Count,
            porColuna,
            colunas[0][0].Numero,
            colunas[0][0].Alternativas.Count,
            passoAlternativa,
            passoQuestao,
            passoColuna,
            total == colunas.Count * porColuna ? null : total);
    }

    /// <summary>Um quadro por sequência de flags na mesma coluna e com passo constante, de cima para baixo.</summary>
    private static IEnumerable<ElementoQuadroDeFlags> Quadros(IReadOnlyList<FlagGerada> flags, int raio)
    {
        List<List<FlagGerada>> grupos = [];
        foreach (var flag in flags.OrderBy(f => f.Bolha.Y))
        {
            if (grupos.Count > 0 && grupos[^1].Count < ItensPorQuadro && AjustarQuadro([.. grupos[^1], flag], raio) is not null)
            {
                grupos[^1].Add(flag);
            }
            else
            {
                grupos.Add([flag]);
            }
        }

        return grupos.Select((grupo, i) => AjustarQuadro(grupo, raio)! with { Id = $"f{i + 1}" });
    }

    private static ElementoQuadroDeFlags? AjustarQuadro(IReadOnlyList<FlagGerada> grupo, int raio)
    {
        var passos = grupo.Count > 1
            ? Vizinhos(Inclinacao(grupo.Select((f, i) => ((double)i, f.Bolha.Y))))
            : [3 * raio];
        var (passo, y) = Melhor(passos, p => grupo.Select((f, i) => f.Bolha.Y - (i * p)));
        var x = Meio(grupo.Select(f => f.Bolha.X));
        return passo > 0 && grupo.Select((f, i) => Distancia(x, y + (i * passo), f.Bolha.X, f.Bolha.Y)).All(d => d <= Tolerancia)
            ? new ElementoQuadroDeFlags(
                "f", x, y, passo,
                [.. grupo.Select(f => new FlagDoQuadro(f.Nome, Rotulos.GetValueOrDefault(f.Nome, f.Nome)))])
            : null;
    }

    /// <summary>As linhas do código vêm na ordem das letras; o número por linha é o do perfil do template de destino.</summary>
    private static ElementoCodigoDeficiencia Codigo(IReadOnlyList<CodigoGerado> codigo, int raio)
    {
        var porLinha = Math.Max(1, codigo.TakeWhile(c => Math.Abs(c.Bolha.Y - codigo[0].Bolha.Y) <= raio).Count());
        var pontos = codigo.Select((c, i) => (C: i % porLinha, L: i / porLinha, c.Bolha.X, c.Bolha.Y)).ToList();
        var passosX = porLinha > 1 ? Vizinhos(Inclinacao(pontos.Select(p => ((double)p.C, p.X)))) : [3 * raio];
        var passosY = codigo.Count > porLinha ? Vizinhos(Inclinacao(pontos.Select(p => ((double)p.L, p.Y)))) : [3 * raio];
        var (passoX, x) = Melhor(passosX, passo => pontos.Select(p => p.X - (p.C * passo)));
        var (passoY, y) = Melhor(passosY, passo => pontos.Select(p => p.Y - (p.L * passo)));
        return new ElementoCodigoDeficiencia("cod", x, y, passoX, passoY);
    }

    /// <summary>Sem número impresso quando ele invadiria a folga de uma bolha, a região do QR ou a borda.</summary>
    private static ElementoGradeDeQuestoes SemNumeroSobreBolha(
        ElementoGradeDeQuestoes grade, int raio, IReadOnlyList<(double X, double Y)> bolhas, Area qr)
        => GeometriaDoDesenho.BolhasDaGrade(grade)
            .Where(b => b.Alternativa == 0)
            .Any(b => Invade(
                CaixasDeTinta.Numero(b.X, b.Y, raio), raio,
                // A bolha do próprio número pode estar um ponto aquém da reconstruída: a distância a ela é a do
                // desenho, e medi-la na original desligaria a numeração da grade inteira.
                [.. bolhas.Where(o => Distancia(b.X, b.Y, o.X, o.Y) > Tolerancia)], qr))
            ? grade with { Numeracao = false }
            : grade;

    /// <summary>Estreita o rótulo até não invadir nada; se nem estreito couber, o rótulo fica vazio.</summary>
    private static ElementoQuadroDeFlags SemRotuloSobreBolha(
        ElementoQuadroDeFlags quadro, int raio, IReadOnlyList<(double X, double Y)> bolhas, Area qr)
    {
        for (var largura = quadro.LarguraRotulo; largura >= LarguraMinimaDoRotulo; largura -= PassoDoRotulo)
        {
            if (!GeometriaDoDesenho.BolhasDoQuadro(quadro)
                    .Any(b => Invade(CaixasDeTinta.Rotulo(b.X, b.Y, raio, largura), raio, bolhas, qr)))
            {
                return quadro with { LarguraRotulo = largura };
            }
        }

        return quadro with { Itens = [.. quadro.Itens.Select(i => i with { Rotulo = string.Empty })] };
    }

    /// <summary>
    /// Verdadeiro quando a tinta sai da página, cruza a região do QR ou entra na folga de uma bolha (com a tolerância da
    /// conversão): o que a importação não pode criar.
    /// </summary>
    public static bool Invade(Caixa tinta, int raio, IReadOnlyList<(double X, double Y)> bolhas, Area qr)
    {
        // Um ponto a mais de folga: a bolha reconstruída pode andar até a tolerância.
        var folga = (ValidadorDeDesenho.FolgaAteATinta * raio) + Tolerancia;
        var pagina = new Caixa(0, 0, DocumentoDesenho.PaginaA4.Largura, DocumentoDesenho.PaginaA4.Altura);
        return !tinta.DentroDe(pagina) || tinta.Sobrepoe(Caixa.Da(qr)) || bolhas.Any(b => tinta.DistanciaAte(b.X, b.Y) < folga);
    }

    /// <summary>Inclinação da reta de mínimos quadrados.</summary>
    private static double Inclinacao(IEnumerable<(double T, double V)> amostras)
    {
        var lista = amostras.ToList();
        var (t, v) = (lista.Average(a => a.T), lista.Average(a => a.V));
        var divisor = lista.Sum(a => (a.T - t) * (a.T - t));
        return divisor == 0 ? 0 : lista.Sum(a => (a.T - t) * (a.V - v)) / divisor;
    }

    /// <summary>Os dois inteiros em volta do passo ajustado.</summary>
    private static int[] Vizinhos(double passo) => [(int)Math.Floor(passo), (int)Math.Ceiling(passo)];

    /// <summary>O passo que deixa os resíduos mais juntos e a origem no meio deles.</summary>
    private static (int Passo, int Origem) Melhor(IEnumerable<int> passos, Func<int, IEnumerable<double>> residuos)
    {
        var passo = passos.MinBy(p => residuos(p).Max() - residuos(p).Min());
        return (passo, Meio(residuos(passo)));
    }

    private static int Meio(IEnumerable<double> valores)
    {
        var lista = valores.ToList();
        return Arredondar((lista.Min() + lista.Max()) / 2);
    }

    private static int Arredondar(double valor) => (int)Math.Round(valor, MidpointRounding.AwayFromZero);

    private static double Distancia(double x1, double y1, double x2, double y2)
        => Math.Sqrt(((x1 - x2) * (x1 - x2)) + ((y1 - y2) * (y1 - y2)));
}
