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

    public static ImagemDoDesenhoResponse ToResponse(this ImagemDeTemplate i, bool referenciada)
        => new(i.ImagemId, i.Largura, i.Altura, i.Bytes, referenciada);

    /// <summary>O resumo de uma importação; sem nada segmentado, só os avisos.</summary>
    public static DesenhoResponse ComImportacao(
        this DesenhoResponse resposta, ContagemRecuperada? contagem, IReadOnlyList<AvisoDeImportacao> avisos)
        => resposta with
        {
            Recuperados = contagem is null or { Textos: 0, Imagens: 0, Linhas: 0, Retangulos: 0, Ignorados: 0 }
                ? null
                : new RecuperadosResponse(
                    contagem.Textos, contagem.Imagens, contagem.Linhas, contagem.Retangulos, contagem.Ignorados),
            Avisos = [.. avisos.Select(a => new AvisoDeImportacaoResponse(a.Codigo, a.Mensagem))],
        };
}
