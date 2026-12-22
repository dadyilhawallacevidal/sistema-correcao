using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Validacao;

namespace SistemaCorrecao.Infra.Arquivos;

public sealed class OpcoesArmazenamento
{
    public const string Secao = "Armazenamento";

    /// <summary>Pasta raiz dos arquivos (variável <c>Armazenamento__Caminho</c>).</summary>
    public string Caminho { get; set; } = string.Empty;
}

public sealed partial class ArmazenamentoEmDisco : IArmazenamentoArquivos
{
    private readonly string _raiz;

    public ArmazenamentoEmDisco(IOptions<OpcoesArmazenamento> opcoes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(opcoes.Value.Caminho);
        _raiz = Path.GetFullPath(opcoes.Value.Caminho);
    }

    [GeneratedRegex(@"\A[a-z0-9-]+(/[a-z0-9-]+)*\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex ChaveValida();

    public async Task GravarAsync(string chave, ReadOnlyMemory<byte> conteudo, CancellationToken ct)
    {
        var caminho = Caminho(chave);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);

        // Grava em temporário e renomeia: quem lê nunca vê o arquivo pela metade.
        var temporario = $"{caminho}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(temporario, conteudo.ToArray(), ct);
        File.Move(temporario, caminho, overwrite: true);
    }

    public async Task<byte[]?> LerAsync(string chave, CancellationToken ct)
    {
        var caminho = Caminho(chave);
        return File.Exists(caminho) ? await File.ReadAllBytesAsync(caminho, ct) : null;
    }

    public Task ExcluirAsync(string chave, CancellationToken ct)
    {
        var caminho = Caminho(chave);
        if (File.Exists(caminho))
        {
            File.Delete(caminho);
        }

        return Task.CompletedTask;
    }

    public async Task<bool> EstaDisponivelAsync(CancellationToken ct)
    {
        var chave = $"saude/{Guid.NewGuid()}";
        try
        {
            await GravarAsync(chave, new byte[] { 1 }, ct);
            var lido = await LerAsync(chave, ct);
            await ExcluirAsync(chave, ct);
            return lido is [1];
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private string Caminho(string chave)
        => ChaveValida().IsMatch(chave)
            ? Path.Combine(_raiz, chave.Replace('/', Path.DirectorySeparatorChar))
            : throw new ArgumentException($"Chave de arquivo inválida: '{chave}'.", nameof(chave));
}
