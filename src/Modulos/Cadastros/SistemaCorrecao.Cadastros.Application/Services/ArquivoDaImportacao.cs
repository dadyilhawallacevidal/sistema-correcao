using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Cadastros.Application.Services;

/// <summary>A planilha enviada: <c>clientes/{c}/importacoes/{id}.xlsx</c> (contrato do piloto, 1.6).</summary>
public sealed class ArquivoDaImportacao(
    IArmazenamentoArquivos armazenamento,
    IClienteRepositorio clientes,
    IContextoAtual contexto)
{
    public async Task SalvarAsync(Guid importacaoId, Stream conteudo, CancellationToken ct)
        => await armazenamento.SalvarAsync(await ChaveAsync(importacaoId, ct), conteudo, ct);

    /// <summary>Nulo quando o arquivo já não existe.</summary>
    public async Task<byte[]?> LerAsync(Guid importacaoId, CancellationToken ct)
        => await armazenamento.LerBytesAsync(await ChaveAsync(importacaoId, ct), ct);

    public async Task ApagarAsync(Guid importacaoId, CancellationToken ct)
        => await armazenamento.ApagarAsync(await ChaveAsync(importacaoId, ct), ct);

    private async Task<string> ChaveAsync(Guid importacaoId, CancellationToken ct)
    {
        var tenant = contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();
        var cliente = await clientes.ObterPorIdAsync(tenant, ct) ?? throw Erro.NaoEncontrado();
        return ChaveArquivo.Do(cliente.PublicId, "importacoes", $"{importacaoId}.xlsx");
    }
}
