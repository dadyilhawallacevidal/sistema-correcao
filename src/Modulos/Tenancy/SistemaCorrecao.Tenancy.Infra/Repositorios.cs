using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Infra.Dados.Consultas;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Tenancy.Infra;

public sealed class EmpresaRepositorio(AppDbContext db) : IEmpresaRepositorio
{
    public Task<Empresa?> ObterAsync(Guid publicId, CancellationToken ct)
        => db.Empresas.FirstOrDefaultAsync(e => e.PublicId == publicId, ct);

    public Task<Empresa?> ObterPorIdAsync(long id, CancellationToken ct)
        => db.Empresas.FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task<Empresa?> ObterPorDominioAsync(string dominio, CancellationToken ct)
        => db.Empresas.FirstOrDefaultAsync(e => e.Dominio == dominio, ct);

    public Task<bool> ExisteNomeAsync(string nome, long? ignorarId, CancellationToken ct)
        => db.Empresas.AnyAsync(e => e.Nome == nome && e.Id != ignorarId, ct);

    public Task<bool> ExisteSlugAsync(string slug, CancellationToken ct)
        => db.Empresas.AnyAsync(e => e.Slug == slug, ct);

    public async Task<bool> DominioEmUsoAsync(string dominio, long? ignorarEmpresaId, long? ignorarClienteId, CancellationToken ct)
        => await db.Empresas.AnyAsync(e => e.Dominio == dominio && e.Id != ignorarEmpresaId, ct)
            || await db.Clientes.AnyAsync(c => c.Dominio == dominio && c.Id != ignorarClienteId, ct);

    public async Task<Pagina<EmpresaComTotal>> ListarAsync(Consulta consulta, bool? ativo, long? somenteId, CancellationToken ct)
    {
        var query = db.Empresas.AsNoTracking();
        if (somenteId is { } id)
        {
            query = query.Where(e => e.Id == id);
        }

        if (ativo is { } situacao)
        {
            query = query.Where(e => e.Ativo == situacao);
        }

        if (consulta.Busca is { } busca)
        {
            var padrao = BuscaHelper.Contem(busca);
            query = query.Where(e =>
                EF.Functions.Like(EF.Functions.Collate(e.Nome, AppDbContext.ColacaoBusca), padrao, BuscaHelper.Escape)
                || EF.Functions.Like(e.Slug, padrao, BuscaHelper.Escape)
                || EF.Functions.Like(e.Dominio!, padrao, BuscaHelper.Escape));
        }

        var total = await query.CountAsync(ct);
        var itens = await Ordenar(query, consulta)
            .Skip(consulta.Pular)
            .Take(consulta.Pegar)
            .Select(e => new { Empresa = e, Clientes = db.Clientes.Count(c => c.EmpresaId == e.Id) })
            .ToListAsync(ct);

        return new Pagina<EmpresaComTotal>([.. itens.Select(i => new EmpresaComTotal(i.Empresa, i.Clientes))], total);
    }

    public Task<int> ContarClientesAsync(long empresaId, CancellationToken ct)
        => db.Clientes.CountAsync(c => c.EmpresaId == empresaId, ct);

    public void Adicionar(Empresa empresa) => db.Empresas.Add(empresa);

    private static IQueryable<Empresa> Ordenar(IQueryable<Empresa> query, Consulta consulta)
    {
        IOrderedQueryable<Empresa> Por<TChave>(Expression<Func<Empresa, TChave>> chave)
            => consulta.Decrescente ? query.OrderByDescending(chave) : query.OrderBy(chave);

        var ordenada = consulta.Campo == "criadoEm" ? Por(e => e.CriadoEm) : Por(e => e.Nome);
        return ordenada.ThenBy(e => e.Id);
    }
}

public sealed class ClienteRepositorio(AppDbContext db) : IClienteRepositorio
{
    private IQueryable<Cliente> ComEmpresa => db.Clientes.Include(c => c.Empresa);

    public Task<Cliente?> ObterAsync(Guid publicId, CancellationToken ct)
        => ComEmpresa.FirstOrDefaultAsync(c => c.PublicId == publicId, ct);

    public Task<Cliente?> ObterPorIdAsync(long id, CancellationToken ct)
        => ComEmpresa.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Cliente?> ObterPorDominioAsync(string dominio, CancellationToken ct)
        => ComEmpresa.FirstOrDefaultAsync(c => c.Dominio == dominio, ct);

    public Task<bool> ExisteNomeAsync(long empresaId, string nome, long? ignorarId, CancellationToken ct)
        => db.Clientes.AnyAsync(c => c.EmpresaId == empresaId && c.Nome == nome && c.Id != ignorarId, ct);

    public Task<bool> ExisteSlugAsync(long empresaId, string slug, CancellationToken ct)
        => db.Clientes.AnyAsync(c => c.EmpresaId == empresaId && c.Slug == slug, ct);

    public async Task<Pagina<Cliente>> ListarAsync(Consulta consulta, bool? ativo, long? empresaId, CancellationToken ct)
    {
        var query = ComEmpresa.AsNoTracking();
        if (empresaId is { } id)
        {
            query = query.Where(c => c.EmpresaId == id);
        }

        if (ativo is { } situacao)
        {
            query = query.Where(c => c.Ativo == situacao);
        }

        if (consulta.Busca is { } busca)
        {
            var padrao = BuscaHelper.Contem(busca);
            query = query.Where(c =>
                EF.Functions.Like(EF.Functions.Collate(c.Nome, AppDbContext.ColacaoBusca), padrao, BuscaHelper.Escape)
                || EF.Functions.Like(c.Slug, padrao, BuscaHelper.Escape)
                || EF.Functions.Like(c.Dominio!, padrao, BuscaHelper.Escape));
        }

        var total = await query.CountAsync(ct);
        var itens = await Ordenar(query, consulta).Skip(consulta.Pular).Take(consulta.Pegar).ToListAsync(ct);

        return new Pagina<Cliente>(itens, total);
    }

    public async Task<IReadOnlyList<Cliente>> ListarAtivosAsync(long? empresaId, CancellationToken ct)
        => await ComEmpresa
            .AsNoTracking()
            .Where(c => c.Ativo && c.Empresa!.Ativo && (empresaId == null || c.EmpresaId == empresaId))
            .OrderBy(c => c.Nome)
            .ThenBy(c => c.Id)
            .ToListAsync(ct);

    public void Adicionar(Cliente cliente) => db.Clientes.Add(cliente);

    private static IQueryable<Cliente> Ordenar(IQueryable<Cliente> query, Consulta consulta)
    {
        IOrderedQueryable<Cliente> Por<TChave>(Expression<Func<Cliente, TChave>> chave)
            => consulta.Decrescente ? query.OrderByDescending(chave) : query.OrderBy(chave);

        var ordenada = consulta.Campo == "criadoEm" ? Por(c => c.CriadoEm) : Por(c => c.Nome);
        return ordenada.ThenBy(c => c.Id);
    }
}

public sealed class UnidadeRepositorio(AppDbContext db) : IUnidadeRepositorio
{
    public Task<Unidade?> ObterAsync(Guid publicId, CancellationToken ct)
        => db.Unidades.FirstOrDefaultAsync(u => u.PublicId == publicId, ct);

    public async Task<Pagina<Unidade>> ListarAsync(
        Consulta consulta,
        bool? ativo,
        string? distrito,
        long? somenteId,
        CancellationToken ct)
    {
        var query = Restrita(somenteId).AsNoTracking();
        if (ativo is { } situacao)
        {
            query = query.Where(u => u.Ativo == situacao);
        }

        if (distrito is not null)
        {
            query = query.Where(u => u.Distrito == distrito);
        }

        if (consulta.Busca is { } busca)
        {
            var padrao = BuscaHelper.Contem(busca);
            query = query.Where(u =>
                EF.Functions.Like(EF.Functions.Collate(u.Nome, AppDbContext.ColacaoBusca), padrao, BuscaHelper.Escape)
                || EF.Functions.Like(u.CodigoInep!, padrao, BuscaHelper.Escape));
        }

        var total = await query.CountAsync(ct);
        var itens = await Ordenar(query, consulta).Skip(consulta.Pular).Take(consulta.Pegar).ToListAsync(ct);

        return new Pagina<Unidade>(itens, total);
    }

    public async Task<IReadOnlyList<string>> ListarDistritosAsync(long? somenteId, CancellationToken ct)
        => await Restrita(somenteId)
            .Where(u => u.Distrito != null && u.Distrito != "")
            .Select(u => u.Distrito!)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(ct);

    public Task<bool> ExisteNomeAsync(string nome, long? ignorarId, CancellationToken ct)
        => db.Unidades.AnyAsync(u => u.Nome == nome && u.Id != ignorarId, ct);

    public Task<bool> ExisteInepAsync(string codigoInep, long? ignorarId, CancellationToken ct)
        => db.Unidades.AnyAsync(u => u.CodigoInep == codigoInep && u.Id != ignorarId, ct);

    public Task<Unidade?> ObterDoClienteAsync(long clienteId, Guid publicId, CancellationToken ct)
        => DoCliente(clienteId).FirstOrDefaultAsync(u => u.PublicId == publicId, ct);

    public Task<Unidade?> ObterPorIdDoClienteAsync(long clienteId, long id, CancellationToken ct)
        => DoCliente(clienteId).FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<long?> ObterEmpresaDaUnidadeAsync(Guid publicId, CancellationToken ct)
        => (from u in db.Unidades.IgnoreQueryFilters()
            where u.PublicId == publicId
            join c in db.Clientes on u.TenantId equals c.Id
            select (long?)c.EmpresaId).FirstOrDefaultAsync(ct);

    public void Adicionar(Unidade unidade) => db.Unidades.Add(unidade);

    /// <summary>Único ponto que ignora o filtro global, sempre com o cliente explícito.</summary>
    private IQueryable<Unidade> DoCliente(long clienteId)
        => db.Unidades.IgnoreQueryFilters().Where(u => u.TenantId == clienteId);

    private IQueryable<Unidade> Restrita(long? somenteId)
        => somenteId is { } id ? db.Unidades.Where(u => u.Id == id) : db.Unidades;

    private static IQueryable<Unidade> Ordenar(IQueryable<Unidade> query, Consulta consulta)
    {
        IOrderedQueryable<Unidade> Por<TChave>(Expression<Func<Unidade, TChave>> chave)
            => consulta.Decrescente ? query.OrderByDescending(chave) : query.OrderBy(chave);

        var ordenada = consulta.Campo switch
        {
            "distrito" => Por(u => u.Distrito),
            "criadoEm" => Por(u => u.CriadoEm),
            _ => Por(u => u.Nome),
        };

        return ordenada.ThenBy(u => u.Id);
    }
}
