using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Avaliacoes.Application.Services;

/// <summary>Regras de acesso a simulado comuns aos serviços: cliente, escopo de unidade e exclusão.</summary>
public sealed class AcessoAoSimulado(ISimuladoRepositorio simulados, IContextoAtual contexto)
{
    public long Tenant => contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

    /// <summary>404 para o que é de outro cliente ou não tem turma na unidade do usuário.</summary>
    public async Task<Simulado> ObterAsync(Guid id, CancellationToken ct)
    {
        _ = Tenant;
        var simulado = await simulados.ObterAsync(id, ct);
        return simulado is not null && simulado.VisivelPara(contexto.UnidadeId) ? simulado : throw Erro.NaoEncontrado();
    }

    /// <summary>Visível, com permissão de escrita e não excluído.</summary>
    public async Task<Simulado> ObterParaEscritaAsync(Guid id, CancellationToken ct)
    {
        var simulado = await ObterAsync(id, ct);
        ExigirEscrita();
        ExigirNaoExcluido(simulado);
        return simulado;
    }

    /// <summary>Quem é restrito a uma unidade não escreve em simulado nem em gabarito.</summary>
    public void ExigirEscrita()
    {
        if (contexto.UnidadeId is not null)
        {
            throw Erro.AcessoNegado("Seu acesso é restrito a uma unidade.");
        }
    }

    public static void ExigirNaoExcluido(Simulado simulado)
    {
        if (!simulado.Ativo)
        {
            throw Erro.EstadoInvalido("O simulado foi excluído.");
        }
    }

    public static void ExigirNaoEncerrado(Simulado simulado)
    {
        if (simulado.Situacao == Compartilhado.Dominio.SituacaoSimulado.Encerrado)
        {
            throw Erro.EstadoInvalido("O simulado está encerrado.");
        }
    }
}
