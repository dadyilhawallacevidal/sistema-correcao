using SistemaCorrecao.Cadastros.Application.Factories;
using SistemaCorrecao.Cadastros.Application.Portas;
using SistemaCorrecao.Cadastros.Application.Services;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Cadastros.Application.Jobs;

public sealed record ValidarImportacaoParametros(Guid ImportacaoId);

/// <summary>Lê a planilha guardada e grava a conferência linha a linha. Repetir refaz a conferência.</summary>
public sealed class ValidarImportacaoJob(
    IImportacaoRepositorio importacoes,
    IUnidadeRepositorio unidades,
    ITurmaRepositorio turmas,
    IAlunoRepositorio alunos,
    ILeitorDePlanilha leitor,
    ArquivoDaImportacao arquivo,
    IUnidadeDeTrabalho trabalho,
    TimeProvider relogio) : IJobComFalha<ValidarImportacaoParametros>
{
    public async Task ExecutarAsync(ValidarImportacaoParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var importacao = await importacoes.ObterAsync(parametros.ImportacaoId, ct);
        if (importacao is { Estado: EstadoImportacao.Falhou })
        {
            importacao.Retomar(EstadoImportacao.Validando);
        }

        if (importacao is not { Estado: EstadoImportacao.Validando })
        {
            return;
        }

        var dados = await LerAsync(importacao, ct);
        await contexto.DefinirTotalAsync(dados.Count, ct);
        var analise = AnaliseDeImportacao.Analisar(dados, await ContextoAsync(importacao, dados, ct));

        await trabalho.EmTransacaoAsync(
            async () =>
            {
                await importacoes.ApagarLinhasAsync(importacao.Id, ct);
                importacoes.Adicionar(ImportacaoFactory.Linhas(importacao.TenantId, importacao.Id, analise));
                importacao.ConcluirValidacao(
                    analise.Count(l => l.Resultado == ResultadoLinha.Pronta),
                    analise.Count(l => l.Resultado == ResultadoLinha.Aviso),
                    analise.Count(l => l.Resultado == ResultadoLinha.Erro));
                await trabalho.SalvarAsync(ct);
                return true;
            },
            ct);
        await contexto.AvancarAsync(dados.Count, 0, ct);
    }

    public async Task AoFalharAsync(ValidarImportacaoParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var importacao = await importacoes.ObterAsync(parametros.ImportacaoId, ct);
        if (importacao is { Estado: EstadoImportacao.Validando })
        {
            importacao.Falhar(relogio.GetUtcNow().UtcDateTime);
            await trabalho.SalvarAsync(ct);
        }
    }

    private async Task<IReadOnlyList<DadosDaLinha>> LerAsync(ImportacaoAlunos importacao, CancellationToken ct)
    {
        var bytes = await arquivo.LerAsync(importacao.PublicId, ct)
            ?? throw new FalhaPermanenteException("A planilha não está mais disponível.");
        using var conteudo = new MemoryStream(bytes, writable: false);
        var planilha = leitor.Ler(conteudo);
        var mapeamento = (await importacoes.MapeamentoAsync(importacao.Id, ct))
            .ToDictionary(m => m.Campo, m => planilha.Colunas.ToList().IndexOf(m.Coluna));

        return
        [
            .. planilha.Linhas.Select(linha =>
            {
                string? Valor(CampoImportacao campo)
                    => mapeamento.TryGetValue(campo, out var indice) && indice >= 0 ? linha.Valores[indice] : null;

                return new DadosDaLinha(
                    linha.Numero,
                    Valor(CampoImportacao.Matricula),
                    Valor(CampoImportacao.Nome),
                    Valor(CampoImportacao.DataNascimento),
                    Valor(CampoImportacao.Unidade),
                    Valor(CampoImportacao.Turma),
                    Valor(CampoImportacao.Serie),
                    Valor(CampoImportacao.Turno),
                    Valor(CampoImportacao.Situacao));
            }),
        ];
    }

    private async Task<ContextoDaAnalise> ContextoAsync(
        ImportacaoAlunos importacao, IReadOnlyList<DadosDaLinha> dados, CancellationToken ct)
    {
        var abertas = await unidades.ListarAsync(
            new Consulta(0, int.MaxValue, null, ConsultaHelper.CampoPadrao, false), true, null, importacao.UnidadeId, ct);
        var matriculas = dados
            .Select(d => d.Matricula)
            .Where(RegrasCadastros.MatriculaValida)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var existentes = await alunos.ObterPorMatriculasAsync(matriculas!, ct);

        return new ContextoDaAnalise(
            [.. abertas.Itens.Select(u => new UnidadeParaImportacao(u.Id, u.Nome, u.CodigoInep))],
            await turmas.ListarAtivasDoAnoAsync(importacao.AnoLetivo, importacao.UnidadeId, ct),
            existentes.ToDictionary(
                a => a.Aluno.Matricula,
                a => new AlunoExistente(a.Aluno.Id, a.UnidadeId),
                StringComparer.OrdinalIgnoreCase),
            importacao.AtualizarExistentes,
            importacao.UnidadeId,
            DateOnly.FromDateTime(relogio.GetUtcNow().UtcDateTime));
    }
}
