using SistemaCorrecao.Cadastros.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Cadastros.Application.Factories;
using SistemaCorrecao.Cadastros.Application.Services;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;

namespace SistemaCorrecao.Cadastros.Application.Jobs;

public sealed record ImportarAlunosParametros(Guid ImportacaoId, bool IgnorarAvisos);

/// <summary>Grava as linhas confirmadas numa transação só: ou entra tudo, ou nada.</summary>
public sealed class ImportarAlunosJob(
    IImportacaoRepositorio importacoes,
    IAlunoRepositorio alunos,
    VerificacaoDeImportacao verificacao,
    IUnidadeDeTrabalho trabalho,
    TimeProvider relogio) : IJobComFalha<ImportarAlunosParametros>
{
    public async Task ExecutarAsync(ImportarAlunosParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var importacao = await importacoes.ObterAsync(parametros.ImportacaoId, ct);
        if (importacao is { Estado: EstadoImportacao.Falhou })
        {
            importacao.Retomar(EstadoImportacao.Importando);
        }

        if (importacao is not { Estado: EstadoImportacao.Importando })
        {
            return;
        }

        var linhas = (await importacoes.LinhasAsync(importacao.Id, ct))
            .Where(l => l.Entra(parametros.IgnorarAvisos))
            .ToList();
        await contexto.DefinirTotalAsync(linhas.Count, ct);

        await trabalho.EmTransacaoAsync(
            async () =>
            {
                var situacao = await verificacao.VerificarAsync(importacao, linhas, ct);
                if (situacao.Motivo is { } motivo)
                {
                    throw new FalhaPermanenteException($"{motivo} Envie a planilha novamente.");
                }

                foreach (var linha in linhas)
                {
                    if (linha.Acao == AcaoLinhaImportacao.Atualizar)
                    {
                        situacao.Existentes[linha.Matricula!].Aluno.AtualizarCom(linha);
                    }
                    else
                    {
                        alunos.Adicionar(AlunoFactory.Create(importacao.TenantId, linha));
                    }
                }

                importacao.ConcluirImportacao(linhas.Count, relogio.GetUtcNow().UtcDateTime);
                await trabalho.SalvarAsync(ct);
                return true;
            },
            ct);
        await contexto.AvancarAsync(linhas.Count, 0, ct);
    }

    public async Task AoFalharAsync(ImportarAlunosParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var importacao = await importacoes.ObterAsync(parametros.ImportacaoId, ct);
        if (importacao is { Estado: EstadoImportacao.Importando })
        {
            importacao.Falhar(relogio.GetUtcNow().UtcDateTime);
            await trabalho.SalvarAsync(ct);
        }
    }
}
