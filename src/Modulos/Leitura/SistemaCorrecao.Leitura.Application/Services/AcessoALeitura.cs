using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application.Services;

/// <summary>O que todo serviço da leitura faz antes e depois de tocar num dado: cliente, unidade, simulado aberto e auditoria.</summary>
public sealed class AcessoALeitura(
    ICartaoRepositorio cartoes,
    IReferenciasDaLeitura referencias,
    IConsultaAvaliacoes avaliacoes,
    IConsultaCadastros cadastros,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto)
{
    /// <summary>Id que não existe: filtro por algo desconhecido devolve vazio, não ignora o filtro.</summary>
    public const long Nenhum = -1;

    public long Tenant => contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

    public long Usuario => contexto.Usuario.Id;

    public long? Unidade => contexto.UnidadeId;

    public async Task<Cartao> CartaoAsync(Guid id, CancellationToken ct)
    {
        _ = Tenant;
        return await cartoes.ObterAsync(id, Unidade, ct) ?? throw Erro.NaoEncontrado();
    }

    /// <summary>Cartão que ainda pode ser alterado: o simulado dele, se houver, está em aplicação (contrato, 2.1).</summary>
    public async Task<Cartao> CartaoAbertoAsync(Guid id, CancellationToken ct)
    {
        var cartao = await CartaoAsync(id, ct);
        await ExigirSimuladoAbertoAsync(cartao.SimuladoId, ct);
        return cartao;
    }

    public async Task<SimuladoRef?> SimuladoAsync(long? id, CancellationToken ct)
        => id is { } chave ? (await avaliacoes.SimuladosPorIdAsync([chave], ct)).FirstOrDefault() : null;

    public async Task ExigirSimuladoAbertoAsync(long? simuladoId, CancellationToken ct)
    {
        if (await SimuladoAsync(simuladoId, ct) is { } simulado)
        {
            ExigirEmAplicacao(simulado);
        }
    }

    public static void ExigirEmAplicacao(SimuladoRef simulado)
    {
        if (simulado.Situacao != SituacaoSimulado.EmAplicacao)
        {
            throw Erro.EstadoInvalido("O simulado não está em aplicação.");
        }
    }

    public async Task<long?> FiltroDeSimuladoAsync(Guid? id, CancellationToken ct)
        => id is { } publico ? (await avaliacoes.SimuladoAsync(publico, ct))?.Id ?? Nenhum : null;

    public async Task<long?> FiltroDeUnidadeAsync(Guid? id, CancellationToken ct)
        => id is { } publico ? await referencias.UnidadeAsync(publico, ct) ?? Nenhum : null;

    public async Task<long?> FiltroDeTurmaAsync(Guid? id, CancellationToken ct)
        => id is { } publico ? (await cadastros.TurmasAsync([publico], ct)).FirstOrDefault()?.Id ?? Nenhum : null;

    /// <summary>O detalhe só leva ids: nada de nome de aluno, motivo digitado ou conteúdo de QR.</summary>
    public Task AuditarAsync(string tipo, string detalhe, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(
                tipo, UsuarioId: Usuario, EmpresaId: contexto.Usuario.EmpresaId, ClienteId: Tenant, Detalhe: detalhe),
            ct);
}
