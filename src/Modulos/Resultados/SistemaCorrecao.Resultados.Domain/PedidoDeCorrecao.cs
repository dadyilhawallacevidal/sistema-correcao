using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Resultados.Domain;

/// <summary>
/// Controle do recálculo: cada pedido sobe <see cref="Versao"/> e o job que lê os dados depois disso iguala
/// <see cref="VersaoAtendida"/>. Enquanto diferirem, o simulado está <c>recalculando</c>.
/// </summary>
public sealed class PedidoDeCorrecao : IDeTenant, IAuditavel
{
    /// <summary>Valor de <see cref="AlunoId"/> quando o pedido é do simulado inteiro.</summary>
    public const long SimuladoInteiro = 0;

    private PedidoDeCorrecao()
    {
    }

    public long Id { get; private set; }

    public long TenantId { get; private set; }

    public long SimuladoId { get; private set; }

    public long AlunoId { get; private set; }

    public long Versao { get; private set; }

    public long VersaoAtendida { get; private set; }

    public DateTime CriadoEm { get; private set; }

    public DateTime AtualizadoEm { get; private set; }
}

/// <summary>O que um job leu ao começar: é isso, e só isso, que ele marca como atendido.</summary>
public sealed record PedidoLido(long Id, long Versao);
