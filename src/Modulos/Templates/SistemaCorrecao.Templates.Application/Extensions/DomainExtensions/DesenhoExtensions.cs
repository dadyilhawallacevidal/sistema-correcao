using System.Text.Json;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;

public static class DesenhoExtensions
{
    public static DesenhoResponse ToResponse(
        this DesenhoLayout d, PerfilDeVersao perfil, LogosDoDesenho logos, Template? importadoDe,
        IReadOnlyList<ProblemaDeDesenho> problemas)
        => new(
            d.Revisao,
            JsonSerializer.SerializeToElement(d.Documento, EsquemaDoDesenho.Opcoes),
            d.Importado,
            importadoDe is null ? null : new OrigemDoDesenhoResponse(importadoDe.PublicId, importadoDe.CodigoQr, importadoDe.Nome),
            d.Revisao == 0 ? null : d.AtualizadoEm,
            new PerfilDoDesenhoResponse(perfil.Flags, perfil.LetrasCodigo, perfil.PorLinha),
            new LogosDoDesenhoResponse(logos.Cliente is not null, logos.Empresa is not null),
            [.. problemas.Select(p => new ProblemaDoDesenhoResponse(p.Codigo, p.Mensagem, p.ElementoId))]);
}
