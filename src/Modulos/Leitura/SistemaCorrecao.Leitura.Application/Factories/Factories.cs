using OmrEngine.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application.Factories;

public static class LoteFactory
{
    public static Lote Create(
        long tenant, DateTime agora, int sequencia, string? descricao, long? simuladoId, long usuarioId, int paginas)
        => new(tenant, $"L-{agora:yyyyMMdd}-{sequencia:000}", descricao, simuladoId, usuarioId, paginas);

    public static LoteArquivo CreateArquivo(Lote lote, string nome, long tamanho)
        => new(lote.TenantId, lote.Id, Nome(nome), tamanho);

    /// <summary>Só o nome, sem caminho: vem do cliente e vai para a tela.</summary>
    private static string Nome(string nome)
    {
        var limpo = Path.GetFileName(nome.Replace('\\', '/'));
        limpo = new string([.. limpo.Where(c => !char.IsControl(c))]);
        limpo = limpo.Length == 0 ? "arquivo" : limpo;
        return limpo.Length > LoteArquivo.NomeMaximo ? limpo[..LoteArquivo.NomeMaximo] : limpo;
    }
}

public static class CartaoFactory
{
    public static Cartao Create(Lote lote, LoteArquivo arquivo, int pagina, long numero, string imagemPagina)
        => new(lote.TenantId, numero, lote.Id, arquivo.Id, pagina, lote.SimuladoId, imagemPagina);

    public static string ChaveDaPagina(Guid cliente, Lote lote, LoteArquivo arquivo, int pagina)
        => ChaveArquivo.Do(cliente, "lotes", lote.PublicId, "paginas", $"{arquivo.PublicId}-{pagina}.png");

    public static string ChaveAlinhada(Guid cliente, Cartao cartao)
        => ChaveArquivo.Do(cliente, "cartoes", cartao.PublicId, "alinhada.png");
}

/// <summary>Traduz o resultado do motor para as linhas que o sistema guarda.</summary>
public static class LeituraFactory
{
    public static LeituraCompleta Create(
        LeituraOmr leitura, LeituraCartao lida)
    {
        var tenant = leitura.TenantId;
        var questoes = lida.Respostas
            .Select(r => new QuestaoLida(
                tenant,
                r.Numero,
                (ClassificacaoLida)Enum.Parse(typeof(ClassificacaoLida), r.Classificacao.ToString()),
                new string([.. r.Marcas.Where(m => m.Marcada && !m.Rasura).Select(m => m.Letra).Take(QuestaoLida.LetrasMaximo)])))
            .ToList();

        var comCodigo = lida.CodigoDeficiencia is { } codigo ? lida.Respostas.Append(codigo) : lida.Respostas;
        var marcas = comCodigo
            .SelectMany(q => q.Marcas.Select(m => new MarcaLida(tenant, q.Numero, m.Letra)
            {
                Preenchimento = Fracao(m.Preenchimento),
                PreenchimentoAnel = Fracao(m.PreenchimentoAnel),
                Marcada = m.Marcada,
                Duvidosa = m.Duvidosa,
                Rasura = m.Rasura,
                ForaDaBolha = m.ForaDaBolha,
            }))
            .ToList();

        var flags = lida.Flags
            .Select(f =>
            {
                var marca = lida.MarcasFlags?.GetValueOrDefault(f.Key);
                return new FlagLida(
                    tenant, f.Key, f.Value, marca?.Duvidosa ?? false, Fracao(marca?.Preenchimento ?? (f.Value ? 1 : 0)));
            })
            .ToList();

        return new LeituraCompleta(
            leitura, questoes, marcas, flags, [.. lida.Avisos.Select(a => new AvisoDeLeitura(tenant, a))]);
    }

    /// <summary>Fração de 0 a 1 como é gravada.</summary>
    public static decimal Fracao(double valor)
        => double.IsFinite(valor) ? Math.Round((decimal)Math.Clamp(valor, 0, 1), 3) : 0;
}

public static class RevisaoFactory
{
    public static Revisao Create(
        Cartao cartao,
        AcaoRevisao acao,
        long usuarioId,
        int? numero = null,
        string? flag = null,
        string? anterior = null,
        string? novo = null,
        string? motivo = null)
        => new(cartao.TenantId, cartao.Id, acao, usuarioId, DateTime.UtcNow)
        {
            Numero = numero,
            Flag = flag,
            ValorAnterior = anterior,
            ValorNovo = novo,
            Motivo = motivo?.Trim(),
        };
}

public static class AlertaFactory
{
    public static Alerta CreateDuplicado(Cartao cartao, long cartaoValidoId)
        => new(cartao.TenantId, cartao.Id, MotivosDeAlerta.CartaoJaRecebido, cartaoValidoId: cartaoValidoId);
}
