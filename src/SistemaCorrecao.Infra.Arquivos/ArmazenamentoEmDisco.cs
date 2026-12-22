using System.Security.Cryptography;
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
    private const int Bloco = 81920;

    private static readonly Dictionary<string, string> Tipos = new(StringComparer.Ordinal)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".svg"] = "image/svg+xml",
        [".pdf"] = "application/pdf",
        [".zip"] = "application/zip",
        [".csv"] = "text/csv",
        [".json"] = "application/json",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
    };

    private readonly string _raiz;

    public ArmazenamentoEmDisco(IOptions<OpcoesArmazenamento> opcoes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(opcoes.Value.Caminho);
        _raiz = Path.GetFullPath(opcoes.Value.Caminho);
    }

    // Só minúsculas, dígitos e hífen, com uma extensão no último segmento: não há como sair da raiz.
    [GeneratedRegex(@"\A[a-z0-9-]+(/[a-z0-9-]+)*(\.[a-z0-9]{1,8})?\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex ChaveValida();

    public static string TipoDeConteudo(string chave)
        => Tipos.GetValueOrDefault(Path.GetExtension(chave), "application/octet-stream");

    public async Task<ArquivoArmazenado> SalvarAsync(string chave, Stream conteudo, CancellationToken ct)
    {
        var caminho = Caminho(chave);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);

        // Grava em temporário e renomeia: quem lê nunca vê o arquivo pela metade.
        var temporario = $"{caminho}.{Guid.NewGuid():N}.tmp";
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long tamanho = 0;
        try
        {
            await using (var destino = new FileStream(temporario, FileMode.CreateNew, FileAccess.Write, FileShare.None, Bloco, useAsync: true))
            {
                var bloco = new byte[Bloco];
                int lidos;
                while ((lidos = await conteudo.ReadAsync(bloco, ct)) > 0)
                {
                    hash.AppendData(bloco, 0, lidos);
                    await destino.WriteAsync(bloco.AsMemory(0, lidos), ct);
                    tamanho += lidos;
                }
            }

            File.Move(temporario, caminho, overwrite: true);
        }
        finally
        {
            File.Delete(temporario);
        }

        return new ArquivoArmazenado(chave, TipoDeConteudo(chave), tamanho, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    public Task<ArquivoAberto?> AbrirAsync(string chave, CancellationToken ct)
    {
        var caminho = Caminho(chave);
        if (!File.Exists(caminho))
        {
            return Task.FromResult<ArquivoAberto?>(null);
        }

        var origem = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, Bloco, useAsync: true);
        return Task.FromResult<ArquivoAberto?>(new ArquivoAberto(origem, TipoDeConteudo(chave), origem.Length));
    }

    public Task ApagarAsync(string chave, CancellationToken ct)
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
            await this.SalvarAsync(chave, new byte[] { 1 }, ct);
            var lido = await this.LerBytesAsync(chave, ct);
            await ApagarAsync(chave, ct);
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
