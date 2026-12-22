using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Infra.Persistencia;

internal static class Consultas
{
    /// <summary>Com escopo de unidade, só o cartão identificado de um aluno dela.</summary>
    public static IQueryable<Cartao> DaUnidade(this IQueryable<Cartao> query, long? unidade)
        => unidade is { } u ? query.Where(c => c.AlunoId != null && c.UnidadeId == u) : query;

    public static IQueryable<Cartao> Filtrar(this IQueryable<Cartao> query, FiltroDeCartoes filtro)
    {
        query = query.DaUnidade(filtro.UnidadeDoUsuario);
        if (filtro.LoteId is { } lote)
        {
            query = query.Where(c => c.LoteId == lote);
        }

        if (filtro.SimuladoId is { } simulado)
        {
            query = query.Where(c => c.SimuladoId == simulado);
        }

        if (filtro.UnidadeId is { } unidade)
        {
            query = query.Where(c => c.UnidadeId == unidade);
        }

        if (filtro.TurmaId is { } turma)
        {
            query = query.Where(c => c.TurmaId == turma);
        }

        if (filtro.Estado is { } estado)
        {
            query = query.Where(c => c.Estado == estado);
        }

        if (filtro.Busca is { } busca)
        {
            var alunos = busca.AlunoIds;
            var numero = busca.Numero;
            query = query.Where(c => c.Numero == numero || (c.AlunoId != null && alunos.Contains(c.AlunoId.Value)));
        }

        return query;
    }
}

internal sealed class LoteRepositorio(AppDbContext db) : ILoteRepositorio
{
    public void Adicionar(Lote lote) => db.Set<Lote>().Add(lote);

    public void Adicionar(LoteArquivo arquivo) => db.Set<LoteArquivo>().Add(arquivo);

    public Task<Lote?> ObterAsync(Guid publicId, long? unidadeDoUsuario, long? usuario, CancellationToken ct)
        => Visiveis(db.Set<Lote>(), unidadeDoUsuario, usuario).FirstOrDefaultAsync(l => l.PublicId == publicId, ct);

    public Task<Lote?> ObterPorIdAsync(long id, CancellationToken ct)
        => db.Set<Lote>().FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<IReadOnlyList<Lote>> PorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => await db.Set<Lote>().AsNoTracking().Where(l => ids.Contains(l.Id)).ToListAsync(ct);

    public async Task<Pagina<Lote>> ListarAsync(Consulta consulta, FiltroDeLotes filtro, CancellationToken ct)
    {
        var query = Visiveis(db.Set<Lote>().AsNoTracking(), filtro.UnidadeDoUsuario, filtro.Usuario);
        if (filtro.SimuladoId is { } simulado)
        {
            query = query.Where(l => l.SimuladoId == simulado);
        }

        if (filtro.De is { } de)
        {
            query = query.Where(l => l.CriadoEm >= de);
        }

        if (filtro.Ate is { } ate)
        {
            query = query.Where(l => l.CriadoEm < ate);
        }

        if (filtro.Estado is { } estado)
        {
            query = PorEstado(query, estado);
        }

        var total = await query.CountAsync(ct);
        var ordenada = consulta.Decrescente
            ? query.OrderByDescending(l => l.CriadoEm).ThenByDescending(l => l.Id)
            : query.OrderBy(l => l.CriadoEm).ThenBy(l => l.Id);
        var itens = await ordenada.Skip(consulta.Pular).Take(consulta.Pegar).ToListAsync(ct);

        return new Pagina<Lote>(itens, total);
    }

    public async Task<IReadOnlyList<LoteArquivo>> ArquivosAsync(long loteId, CancellationToken ct)
        => await db.Set<LoteArquivo>().Where(a => a.LoteId == loteId).OrderBy(a => a.Id).ToListAsync(ct);

    public Task<bool> HaNaFilaAsync(long simuladoId, CancellationToken ct)
        => db.Set<Lote>().AnyAsync(
            l => (l.SimuladoId == simuladoId || l.SimuladoId == null)
                && (l.Fase == FaseLote.Recebido || l.Fase == FaseLote.Dividindo),
            ct);

    public async Task<IReadOnlyList<ContagemPorEstado>> ContarAsync(
        IReadOnlyCollection<long> loteIds, long? unidadeDoUsuario, CancellationToken ct)
        => await db.Set<Cartao>()
            .DaUnidade(unidadeDoUsuario)
            .Where(c => loteIds.Contains(c.LoteId))
            .GroupBy(c => new { c.LoteId, c.Estado })
            .Select(g => new ContagemPorEstado(g.Key.LoteId, g.Key.Estado, g.Count()))
            .ToListAsync(ct);

    private IQueryable<Lote> Visiveis(IQueryable<Lote> query, long? unidade, long? usuario)
    {
        if (unidade is null)
        {
            return query;
        }

        var daUnidade = db.Set<Cartao>().DaUnidade(unidade);
        return query.Where(l => l.EnviadoPor == usuario || daUnidade.Any(c => c.LoteId == l.Id));
    }

    /// <summary>
    /// O mesmo cálculo de <see cref="RegrasDeLeitura.EstadoDoLote"/>, em SQL, sobre todos os cartões do lote,
    /// qualquer que seja a unidade de quem pede.
    /// </summary>
    private IQueryable<Lote> PorEstado(IQueryable<Lote> query, EstadoLote estado)
    {
        var cartoes = db.Set<Cartao>();
        var emLeitura = cartoes.Where(c => c.Estado == EstadoCartao.Recebido || c.Estado == EstadoCartao.Processando);
        var pendentes = cartoes.Where(c => c.Estado == EstadoCartao.RequerRevisao
            || c.Estado == EstadoCartao.NaoIdentificado
            || c.Estado == EstadoCartao.Duplicado
            || c.Estado == EstadoCartao.Erro);
        var todos = db.Set<Cartao>();
        var lidos = query.Where(l => l.Fase == FaseLote.Lendo);

        return estado switch
        {
            EstadoLote.Recebido => query.Where(l => l.Fase == FaseLote.Recebido),
            EstadoLote.Dividindo => query.Where(l => l.Fase == FaseLote.Dividindo),
            EstadoLote.Falhou => query.Where(l => l.Fase == FaseLote.Falhou),
            EstadoLote.Lendo => lidos.Where(l => emLeitura.Any(c => c.LoteId == l.Id)),
            EstadoLote.ConcluidoComPendencias => lidos.Where(l => !emLeitura.Any(c => c.LoteId == l.Id)
                && (pendentes.Any(c => c.LoteId == l.Id) || todos.Count(c => c.LoteId == l.Id) < l.TotalPaginas)),
            _ => lidos.Where(l => !emLeitura.Any(c => c.LoteId == l.Id)
                && !pendentes.Any(c => c.LoteId == l.Id)
                && todos.Count(c => c.LoteId == l.Id) >= l.TotalPaginas),
        };
    }
}

internal sealed class CartaoRepositorio(AppDbContext db, ITenantAtual tenant) : ICartaoRepositorio
{
    public void Adicionar(Cartao cartao) => db.Set<Cartao>().Add(cartao);

    public void Adicionar(CartaoResposta resposta) => db.Set<CartaoResposta>().Add(resposta);

    public void Adicionar(CartaoFlag flag) => db.Set<CartaoFlag>().Add(flag);

    public void Adicionar(Revisao revisao) => db.Set<Revisao>().Add(revisao);

    public void Remover(CartaoResposta resposta) => db.Set<CartaoResposta>().Remove(resposta);

    public void Remover(CartaoFlag flag) => db.Set<CartaoFlag>().Remove(flag);

    public Task<Cartao?> ObterAsync(Guid publicId, long? unidadeDoUsuario, CancellationToken ct)
        => db.Set<Cartao>().DaUnidade(unidadeDoUsuario).FirstOrDefaultAsync(c => c.PublicId == publicId, ct);

    public async Task<IReadOnlyList<Cartao>> PorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => await db.Set<Cartao>().Where(c => ids.Contains(c.Id)).ToListAsync(ct);

    public Task<Cartao?> ObterValidoAsync(long simuladoId, long alunoId, CancellationToken ct)
        => db.Set<Cartao>().FirstOrDefaultAsync(c => c.SimuladoId == simuladoId && c.AlunoValidoId == alunoId, ct);

    public async Task<IReadOnlyList<Cartao>> ValidosAsync(long simuladoId, long? alunoId, CancellationToken ct)
        => await db.Set<Cartao>()
            .AsNoTracking()
            .Where(c => c.SimuladoId == simuladoId && c.AlunoValidoId != null
                && (alunoId == null || c.AlunoValidoId == alunoId))
            .OrderBy(c => c.Numero)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Cartao>> DoLoteAsync(long loteId, CancellationToken ct)
        => await db.Set<Cartao>().Where(c => c.LoteId == loteId).OrderBy(c => c.Numero).ToListAsync(ct);

    public async Task<Pagina<Cartao>> ListarAsync(Consulta consulta, FiltroDeCartoes filtro, CancellationToken ct)
    {
        var query = db.Set<Cartao>().AsNoTracking().Filtrar(filtro);
        var total = await query.CountAsync(ct);
        var ordenada = consulta.Decrescente ? query.OrderByDescending(c => c.Numero) : query.OrderBy(c => c.Numero);
        var itens = await ordenada.Skip(consulta.Pular).Take(consulta.Pegar).ToListAsync(ct);

        return new Pagina<Cartao>(itens, total);
    }

    public Task<Cartao?> PrimeiroAsync(FiltroDeCartoes filtro, long depoisDe, CancellationToken ct)
        => db.Set<Cartao>()
            .AsNoTracking()
            .Filtrar(filtro)
            .Where(c => c.Numero > depoisDe)
            .OrderBy(c => c.Numero)
            .FirstOrDefaultAsync(ct);

    public Task<int> ContarAsync(FiltroDeCartoes filtro, CancellationToken ct)
        => db.Set<Cartao>().Filtrar(filtro).CountAsync(ct);

    public Task<bool> HaAguardandoLeituraAsync(long simuladoId, CancellationToken ct)
        => db.Set<Cartao>().AnyAsync(
            c => (c.SimuladoId == simuladoId || c.SimuladoId == null)
                && (c.Estado == EstadoCartao.Recebido || c.Estado == EstadoCartao.Processando),
            ct);

    public async Task<IReadOnlyDictionary<long, int>> ContarLidosAsync(
        IReadOnlyCollection<long> simuladoIds, long? unidadeDoUsuario, CancellationToken ct)
        => await db.Set<Cartao>()
            .DaUnidade(unidadeDoUsuario)
            .Where(c => c.SimuladoId != null && simuladoIds.Contains(c.SimuladoId.Value)
                && c.LeituraAtualId != null && c.Estado != EstadoCartao.Descartado)
            .GroupBy(c => c.SimuladoId!.Value)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Total, ct);

    public async Task<IReadOnlyList<CartaoResposta>> RespostasAsync(
        IReadOnlyCollection<long> cartaoIds, CancellationToken ct)
        => await db.Set<CartaoResposta>()
            .Where(r => cartaoIds.Contains(r.CartaoId))
            .OrderBy(r => r.Numero)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CartaoFlag>> FlagsAsync(IReadOnlyCollection<long> cartaoIds, CancellationToken ct)
        => await db.Set<CartaoFlag>().Where(f => cartaoIds.Contains(f.CartaoId)).ToListAsync(ct);

    public async Task BloquearAlunoAsync(long simuladoId, long alunoId, CancellationToken ct)
    {
        var chave = $"leitura:{tenant.TenantId ?? throw Erro.ClienteAtivoObrigatorio()}:{simuladoId}:{alunoId}";
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({chave}, 0))", ct);
    }

    public async Task AdicionarLeituraAsync(LeituraCompleta leitura, CancellationToken ct)
    {
        db.Set<LeituraOmr>().Add(leitura.Leitura);
        await db.SaveChangesAsync(ct);

        foreach (var questao in leitura.Questoes)
        {
            questao.Ligar(leitura.Leitura.Id);
        }

        foreach (var marca in leitura.Marcas)
        {
            marca.Ligar(leitura.Leitura.Id);
        }

        foreach (var flag in leitura.Flags)
        {
            flag.Ligar(leitura.Leitura.Id);
        }

        foreach (var aviso in leitura.Avisos)
        {
            aviso.Ligar(leitura.Leitura.Id);
        }

        db.Set<QuestaoLida>().AddRange(leitura.Questoes);
        db.Set<MarcaLida>().AddRange(leitura.Marcas);
        db.Set<FlagLida>().AddRange(leitura.Flags);
        db.Set<AvisoDeLeitura>().AddRange(leitura.Avisos);
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> ProximaSequenciaAsync(long cartaoId, CancellationToken ct)
        => (await db.Set<LeituraOmr>().Where(l => l.CartaoId == cartaoId).MaxAsync(l => (int?)l.Sequencia, ct) ?? 0) + 1;

    public async Task<LeituraCompleta?> LeituraAsync(long leituraId, CancellationToken ct)
    {
        var leitura = await db.Set<LeituraOmr>().AsNoTracking().FirstOrDefaultAsync(l => l.Id == leituraId, ct);
        if (leitura is null)
        {
            return null;
        }

        return new LeituraCompleta(
            leitura,
            await db.Set<QuestaoLida>().AsNoTracking().Where(q => q.LeituraId == leituraId).OrderBy(q => q.Numero).ToListAsync(ct),
            await db.Set<MarcaLida>().AsNoTracking().Where(m => m.LeituraId == leituraId).ToListAsync(ct),
            await db.Set<FlagLida>().AsNoTracking().Where(f => f.LeituraId == leituraId).ToListAsync(ct),
            await db.Set<AvisoDeLeitura>().AsNoTracking().Where(a => a.LeituraId == leituraId).OrderBy(a => a.Id).ToListAsync(ct));
    }
}

internal sealed class AlertaRepositorio(AppDbContext db) : IAlertaRepositorio
{
    public void Adicionar(Alerta alerta) => db.Set<Alerta>().Add(alerta);

    public Task<Alerta?> AbertoDoCartaoAsync(long cartaoId, CancellationToken ct)
        => db.Set<Alerta>().FirstOrDefaultAsync(a => a.CartaoId == cartaoId && a.Situacao == SituacaoAlerta.Aberto, ct);

    public async Task<Pagina<AlertaDeCartao>> ListarAsync(
        Consulta consulta, FiltroDeAlertas filtro, CancellationToken ct)
    {
        var alertas = db.Set<Alerta>().AsNoTracking().Where(a => a.Situacao == filtro.Situacao);
        if (filtro.Tipo is { } tipo)
        {
            alertas = alertas.Where(a => a.Tipo == tipo);
        }

        var query = alertas.Join(
            db.Set<Cartao>().AsNoTracking().Filtrar(filtro.Cartoes),
            a => a.CartaoId,
            c => c.Id,
            (a, c) => new { Alerta = a, Cartao = c });

        var total = await query.CountAsync(ct);
        var ordenada = consulta.Decrescente
            ? query.OrderByDescending(x => x.Cartao.Numero).ThenByDescending(x => x.Alerta.Id)
            : query.OrderBy(x => x.Cartao.Numero).ThenBy(x => x.Alerta.Id);
        var itens = await ordenada.Skip(consulta.Pular).Take(consulta.Pegar).ToListAsync(ct);

        return new Pagina<AlertaDeCartao>([.. itens.Select(x => new AlertaDeCartao(x.Alerta, x.Cartao))], total);
    }

    public async Task<IReadOnlyDictionary<TipoAlerta, int>> ContarAbertosAsync(
        FiltroDeCartoes filtro, CancellationToken ct)
        => await db.Set<Alerta>()
            .Where(a => a.Situacao == SituacaoAlerta.Aberto && db.Set<Cartao>().Filtrar(filtro).Any(c => c.Id == a.CartaoId))
            .GroupBy(a => a.Tipo)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Total, ct);
}

internal sealed class ReferenciasDaLeitura(AppDbContext db, ITenantAtual tenant) : IReferenciasDaLeitura
{
    public Task<Guid> ClienteAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw Erro.ClienteAtivoObrigatorio();
        return db.Clientes.Where(c => c.Id == id).Select(c => c.PublicId).SingleAsync(ct);
    }

    public Task<long?> UnidadeAsync(Guid publicId, CancellationToken ct)
        => db.Unidades.Where(u => u.PublicId == publicId).Select(u => (long?)u.Id).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyDictionary<long, string>> NomesDeUnidadesAsync(
        IReadOnlyCollection<long> ids, CancellationToken ct)
        => await db.Unidades.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nome, ct);

    public async Task<IReadOnlyDictionary<long, string>> NomesDeUsuariosAsync(
        IReadOnlyCollection<long> ids, CancellationToken ct)
        => await db.Usuarios.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nome, ct);
}
