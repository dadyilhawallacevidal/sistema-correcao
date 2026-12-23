using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>A versão que vai para o editor quando o pedido não diz qual (contrato <c>api-desenho-v2</c>).</summary>
public static class MasterDaVersaoHelper
{
    /// <summary>
    /// A publicada; senão a mais recente com layout do master atual; senão a mais recente com layout; nulo quando
    /// nenhuma serve.
    /// </summary>
    public static VersaoLayout? Escolher(VersaoLayout? publicada, IEnumerable<VersaoLayout> versoes, string? masterHash)
    {
        if (publicada is { TemGeometria: true })
        {
            return publicada;
        }

        var comLayout = versoes.Where(v => v.TemGeometria).OrderByDescending(v => v.Versao).ToList();
        return comLayout.FirstOrDefault(v => v.MasterHash == masterHash) ?? comLayout.FirstOrDefault();
    }
}
