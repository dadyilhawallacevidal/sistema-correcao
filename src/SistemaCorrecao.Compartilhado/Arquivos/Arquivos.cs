using SistemaCorrecao.Compartilhado.Resultados;

namespace SistemaCorrecao.Compartilhado.Arquivos;

/// <summary>Arquivo gravado: o que os módulos guardam no banco junto com a chave.</summary>
public sealed record ArquivoArmazenado(string Chave, string TipoConteudo, long Tamanho, string Sha256);

/// <summary>Arquivo aberto para leitura. Quem recebe descarta (ou entrega o stream à resposta HTTP).</summary>
public sealed class ArquivoAberto(Stream conteudo, string tipoConteudo, long tamanho) : IAsyncDisposable
{
    public Stream Conteudo { get; } = conteudo;

    public string TipoConteudo { get; } = tipoConteudo;

    public long Tamanho { get; } = tamanho;

    public ValueTask DisposeAsync() => Conteudo.DisposeAsync();
}

/// <summary>
/// Armazenamento de arquivos (disco ou objeto). Arquivos nunca vão para o banco. A chave é um caminho
/// relativo em minúsculas (ver <see cref="ChaveArquivo"/>); o tipo de conteúdo vem da extensão dela.
/// </summary>
public interface IArmazenamentoArquivos
{
    /// <summary>Grava (ou substitui) o arquivo, lendo o stream a partir da posição atual.</summary>
    Task<ArquivoArmazenado> SalvarAsync(string chave, Stream conteudo, CancellationToken ct);

    /// <summary>Nulo quando não existe.</summary>
    Task<ArquivoAberto?> AbrirAsync(string chave, CancellationToken ct);

    /// <summary>Apagar o que não existe não é erro.</summary>
    Task ApagarAsync(string chave, CancellationToken ct);

    /// <summary>Grava e lê um arquivo de teste (health check).</summary>
    Task<bool> EstaDisponivelAsync(CancellationToken ct);
}

public static class ArmazenamentoExtensions
{
    public static async Task<ArquivoArmazenado> SalvarAsync(
        this IArmazenamentoArquivos armazenamento, string chave, ReadOnlyMemory<byte> conteudo, CancellationToken ct)
    {
        using var origem = new MemoryStream(conteudo.ToArray(), writable: false);
        return await armazenamento.SalvarAsync(chave, origem, ct);
    }

    public static async Task<byte[]?> LerBytesAsync(
        this IArmazenamentoArquivos armazenamento, string chave, CancellationToken ct)
    {
        await using var arquivo = await armazenamento.AbrirAsync(chave, ct);
        if (arquivo is null)
        {
            return null;
        }

        using var destino = new MemoryStream();
        await arquivo.Conteudo.CopyToAsync(destino, ct);
        return destino.ToArray();
    }
}

/// <summary>Chaves dos dados de cliente: <c>clientes/{clienteId}/{area}/…</c>.</summary>
public static class ChaveArquivo
{
    /// <summary>Chave nova, sem colisão: <c>clientes/{c}/{area}/{guid}.{extensao}</c>.</summary>
    public static string Nova(Guid clienteId, string area, string extensao)
        => $"clientes/{clienteId}/{area}/{Guid.CreateVersion7()}.{extensao}";

    /// <summary>Chave de nome fixo (contrato 1.6): <c>Do(c, "templates", t, "master.png")</c>.</summary>
    public static string Do(Guid clienteId, params object[] partes) => $"clientes/{clienteId}/{string.Join('/', partes)}";
}

public sealed record LogoProcessada(string TipoConteudo, byte[] Conteudo, string Hash);

public interface IProcessadorLogo
{
    /// <summary>Detecta o tipo pelo conteúdo, valida e sanitiza.</summary>
    Resultado<LogoProcessada> Processar(ReadOnlyMemory<byte> conteudo, string? tipoDeclarado);
}
