using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Infra.Dados.Consultas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Infra.Persistencia;

public sealed class TemplateRepositorio(AppDbContext db) : ITemplateRepositorio
{
    private IQueryable<Template> Todos => db.Set<Template>();

    public Task<Template?> ObterAsync(Guid publicId, CancellationToken ct)
        => Todos.FirstOrDefaultAsync(t => t.PublicId == publicId, ct);

    public Task<Template?> ObterPorIdAsync(long id, CancellationToken ct)
        => Todos.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<Template?> ObterPorCodigoQrAsync(int codigoQr, CancellationToken ct)
        => Todos.FirstOrDefaultAsync(t => t.CodigoQr == codigoQr, ct);

    public Task<bool> ExisteCodigoQrAsync(int codigoQr, long? ignorarId, CancellationToken ct)
        => Todos.AnyAsync(t => t.CodigoQr == codigoQr && t.Id != ignorarId, ct);

    public async Task<IReadOnlySet<int>> CodigosQrAsync(CancellationToken ct)
        => (await Todos.Select(t => t.CodigoQr).ToListAsync(ct)).ToHashSet();

    public async Task<Pagina<TemplateNaLista>> ListarAsync(
        Consulta consulta, FiltroDeTemplates filtro, CancellationToken ct)
    {
        var query = Todos.AsNoTracking();
        if (filtro.Tipo is { } tipo)
        {
            query = query.Where(t => t.Tipo == tipo);
        }

        if (filtro.Situacao is { } situacao)
        {
            query = query.Where(t => t.Situacao == situacao);
        }

        if (filtro.QtdAlternativas is { } alternativas)
        {
            query = query.Where(t => t.QtdAlternativas == alternativas);
        }

        if (filtro.QtdQuestoes is { } questoes)
        {
            query = query.Where(t => t.QtdQuestoes == questoes);
        }

        if (consulta.Busca is { } busca)
        {
            query = query.Buscar(busca, t => t.Nome, t => t.CodigoQr.ToString());
        }

        var total = await query.CountAsync(ct);
        var itens = await Ordenar(query, consulta)
            .Skip(consulta.Pular)
            .Take(consulta.Pegar)
            .Select(t => new
            {
                Template = t,
                Publicada = db.Set<VersaoLayout>()
                    .Where(l => l.TemplateId == t.Id && l.Situacao == SituacaoLayout.Publicada)
                    .Select(l => (int?)l.Versao)
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        return new Pagina<TemplateNaLista>([.. itens.Select(i => new TemplateNaLista(i.Template, i.Publicada))], total);
    }

    public void Adicionar(Template template) => db.Add(template);

    private static IQueryable<Template> Ordenar(IQueryable<Template> query, Consulta consulta)
    {
        IOrderedQueryable<Template> Por<TChave>(Expression<Func<Template, TChave>> chave)
            => consulta.Decrescente ? query.OrderByDescending(chave) : query.OrderBy(chave);

        var ordenada = consulta.Campo == "nome" ? Por(t => t.Nome) : Por(t => t.CodigoQr);
        return ordenada.ThenBy(t => t.Id);
    }
}

public sealed class VersaoLayoutRepositorio(AppDbContext db) : IVersaoLayoutRepositorio
{
    private IQueryable<VersaoLayout> Todos => db.Set<VersaoLayout>();

    public Task<VersaoLayout?> ObterAsync(long templateId, int versao, CancellationToken ct)
        => Todos.FirstOrDefaultAsync(l => l.TemplateId == templateId && l.Versao == versao, ct);

    public Task<VersaoLayout?> ObterPorIdAsync(long id, CancellationToken ct)
        => Todos.FirstOrDefaultAsync(l => l.Id == id, ct);

    public Task<VersaoLayout?> ObterPorPublicIdAsync(Guid publicId, CancellationToken ct)
        => Todos.FirstOrDefaultAsync(l => l.PublicId == publicId, ct);

    public Task<VersaoLayout?> PublicadaAsync(long templateId, CancellationToken ct)
        => Todos.FirstOrDefaultAsync(l => l.TemplateId == templateId && l.Situacao == SituacaoLayout.Publicada, ct);

    public async Task<VersaoLayout?> DeReferenciaAsync(
        long templateId, OrigemDoMaster origemDoMaster, CancellationToken ct)
        => await PublicadaAsync(templateId, ct)
            ?? await Todos
                .Where(l => l.TemplateId == templateId && l.Situacao == SituacaoLayout.Rascunho
                    && (origemDoMaster == OrigemDoMaster.Desenho || l.Origem != OrigemLayout.Desenho))
                .OrderByDescending(l => l.Versao)
                .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<VersaoLayout>> ListarAsync(long templateId, CancellationToken ct)
        => await Todos.Where(l => l.TemplateId == templateId).OrderByDescending(l => l.Versao).ToListAsync(ct);

    public async Task<int> UltimaVersaoAsync(long templateId, CancellationToken ct)
        => await Todos.Where(l => l.TemplateId == templateId).MaxAsync(l => (int?)l.Versao, ct) ?? 0;

    public Task<bool> ExtracaoEmAndamentoAsync(long templateId, CancellationToken ct)
        => Todos.AnyAsync(l => l.TemplateId == templateId && l.Situacao == SituacaoLayout.Extraindo, ct);

    public void Adicionar(VersaoLayout layout) => db.Add(layout);
}

public sealed class DesenhoLayoutRepositorio(AppDbContext db) : IDesenhoLayoutRepositorio
{
    private IQueryable<DesenhoLayout> Todos => db.Set<DesenhoLayout>();

    public Task<DesenhoLayout?> ObterAsync(long templateId, CancellationToken ct)
        => Todos.FirstOrDefaultAsync(d => d.TemplateId == templateId, ct);

    public async Task<IReadOnlySet<long>> ComDesenhoAsync(IReadOnlyCollection<long> templateIds, CancellationToken ct)
        => (await Todos.Where(d => templateIds.Contains(d.TemplateId)).Select(d => d.TemplateId).ToListAsync(ct))
            .ToHashSet();

    public void Adicionar(DesenhoLayout desenho) => db.Add(desenho);
}

public sealed class ImagemDeTemplateRepositorio(AppDbContext db) : IImagemDeTemplateRepositorio
{
    private IQueryable<ImagemDeTemplate> Do(long templateId) => db.Set<ImagemDeTemplate>().Where(i => i.TemplateId == templateId);

    public async Task<IReadOnlyList<ImagemDeTemplate>> ListarAsync(long templateId, CancellationToken ct)
        => await Do(templateId).OrderBy(i => i.Id).ToListAsync(ct);

    public Task<ImagemDeTemplate?> ObterAsync(long templateId, Guid imagemId, CancellationToken ct)
        => Do(templateId).FirstOrDefaultAsync(i => i.ImagemId == imagemId, ct);

    public void Adicionar(ImagemDeTemplate imagem) => db.Add(imagem);

    public void Remover(ImagemDeTemplate imagem) => db.Remove(imagem);
}

public sealed class CalibracaoRepositorio(AppDbContext db) : ICalibracaoRepositorio
{
    public Task<CalibracaoTemplate?> AtualAsync(long templateId, CancellationToken ct)
        => db.Set<CalibracaoTemplate>()
            .Where(c => c.TemplateId == templateId)
            .OrderByDescending(c => c.Versao)
            .FirstOrDefaultAsync(ct);

    public void Adicionar(CalibracaoTemplate calibracao) => db.Add(calibracao);
}

public sealed class PosicaoRepositorio(AppDbContext db) : IPosicaoRepositorio
{
    public async Task<IReadOnlyList<PosicaoTemplate>> ListarAsync(long templateId, CancellationToken ct)
        => await db.Set<PosicaoTemplate>().Where(p => p.TemplateId == templateId).ToListAsync(ct);

    public void Adicionar(PosicaoTemplate posicao) => db.Add(posicao);

    public void Remover(PosicaoTemplate posicao) => db.Remove(posicao);
}
