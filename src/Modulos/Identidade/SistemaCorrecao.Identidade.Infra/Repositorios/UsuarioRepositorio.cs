using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Infra.Dados.Consultas;

namespace SistemaCorrecao.Identidade.Infra.Repositorios;

public sealed class UsuarioRepositorio(AppDbContext db) : IUsuarioRepositorio
{
    public Task<Usuario?> ObterAsync(Guid publicId, CancellationToken ct)
        => db.Usuarios.FirstOrDefaultAsync(u => u.PublicId == publicId, ct);

    public Task<Usuario?> ObterPorIdAsync(long id, CancellationToken ct)
        => db.Usuarios.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken ct)
        => db.Usuarios.FirstOrDefaultAsync(u => u.Email == email, ct);

    public Task<bool> ExisteEmailAsync(string email, long? ignorarId, CancellationToken ct)
        => db.Usuarios.AnyAsync(u => u.Email == email && u.Id != ignorarId, ct);

    public Task<bool> ExisteAdminGeralAsync(CancellationToken ct)
        => db.Usuarios.AnyAsync(u => u.Perfil == Perfil.AdminGeral, ct);

    public async Task<PaginaUsuarios> ListarAsync(
        Consulta consulta,
        FiltroUsuarios filtro,
        long? vinculosDoCliente,
        CancellationToken ct)
    {
        var query = db.Usuarios.AsNoTracking();

        if (filtro.EmpresaId is { } empresaId)
        {
            query = query.Where(u => u.EmpresaId == empresaId);
        }

        if (filtro.ClienteId is { } clienteId)
        {
            query = query.Where(u => db.Vinculos.Any(v => v.UsuarioId == u.Id && v.ClienteId == clienteId));
        }

        if (filtro.PerfilMaximo is { } maximo)
        {
            // O perfil é gravado como texto: "até tal nível" vira uma lista.
            var permitidos = Enum.GetValues<Perfil>().Where(p => p <= maximo).ToArray();
            query = query.Where(u => permitidos.Contains(u.Perfil));
        }

        if (filtro.Perfil is { } perfil)
        {
            query = query.Where(u => u.Perfil == perfil);
        }

        if (filtro.Ativo is { } ativo)
        {
            query = query.Where(u => u.Ativo == ativo);
        }

        if (consulta.Busca is { } busca)
        {
            var padrao = BuscaHelper.Contem(busca);
            query = query.Where(u =>
                EF.Functions.Like(u.Nome, padrao, BuscaHelper.Escape) || EF.Functions.Like(u.Email, padrao, BuscaHelper.Escape));
        }

        var total = await query.CountAsync(ct);

        var itens = await Ordenar(query, consulta)
            .Skip(consulta.Pular)
            .Take(consulta.Pegar)
            .Select(u => new
            {
                Usuario = u,
                EmpresaPublicId = db.Empresas.Where(e => e.Id == u.EmpresaId).Select(e => (Guid?)e.PublicId).FirstOrDefault(),
                Vinculos = db.Vinculos.Count(v => v.UsuarioId == u.Id && (vinculosDoCliente == null || v.ClienteId == vinculosDoCliente)),
            })
            .ToListAsync(ct);

        return new PaginaUsuarios([.. itens.Select(i => new UsuarioListado(i.Usuario, i.EmpresaPublicId, i.Vinculos))], total);
    }

    public void Adicionar(Usuario usuario) => db.Usuarios.Add(usuario);

    private static IQueryable<Usuario> Ordenar(IQueryable<Usuario> query, Consulta consulta)
    {
        IOrderedQueryable<Usuario> Por<TChave>(Expression<Func<Usuario, TChave>> chave)
            => consulta.Decrescente ? query.OrderByDescending(chave) : query.OrderBy(chave);

        var ordenada = consulta.Campo switch
        {
            "email" => Por(u => u.Email),
            "ultimoAcessoEm" => Por(u => u.UltimoAcessoEm),
            "criadoEm" => Por(u => u.CriadoEm),
            _ => Por(u => u.Nome),
        };

        return ordenada.ThenBy(u => u.Id);
    }
}
