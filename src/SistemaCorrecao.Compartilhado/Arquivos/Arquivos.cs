using SistemaCorrecao.Compartilhado.Resultados;

namespace SistemaCorrecao.Compartilhado.Arquivos;

/// <summary>Armazenamento de arquivos (disco ou objeto). Arquivos nunca vão para o banco.</summary>
public interface IArmazenamentoArquivos
{
    Task GravarAsync(string chave, ReadOnlyMemory<byte> conteudo, CancellationToken ct);

    Task<byte[]?> LerAsync(string chave, CancellationToken ct);

    Task ExcluirAsync(string chave, CancellationToken ct);

    /// <summary>Grava e lê um arquivo de teste (health check).</summary>
    Task<bool> EstaDisponivelAsync(CancellationToken ct);
}

public sealed record LogoProcessada(string TipoConteudo, byte[] Conteudo, string Hash);

public interface IProcessadorLogo
{
    /// <summary>Detecta o tipo pelo conteúdo, valida e sanitiza.</summary>
    Resultado<LogoProcessada> Processar(ReadOnlyMemory<byte> conteudo, string? tipoDeclarado);
}
