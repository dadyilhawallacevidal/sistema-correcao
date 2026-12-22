using Microsoft.Extensions.Configuration;
using SistemaCorrecao.Templates.Application.Portas;

namespace SistemaCorrecao.Templates.Infra;

/// <summary><c>{CargaInicial:Masters}/{conjunto}/{codigoQr}.png</c>; sem a configuração, não há masters.</summary>
public sealed class OrigemDosMasters(IConfiguration configuracao) : IOrigemDosMasters
{
    public const string Chave = "CargaInicial:Masters";

    /// <param name="conjunto">Só chega aqui um conjunto embutido conhecido (nunca texto livre no caminho).</param>
    public async Task<byte[]?> LerAsync(string conjunto, int codigoQr, CancellationToken ct)
    {
        if (configuracao[Chave] is not { Length: > 0 } diretorio)
        {
            return null;
        }

        var arquivo = Path.Combine(diretorio, conjunto, FormattableString.Invariant($"{codigoQr}.png"));
        return File.Exists(arquivo) ? await File.ReadAllBytesAsync(arquivo, ct) : null;
    }
}
