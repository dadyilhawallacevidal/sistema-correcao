using NSubstitute;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Application.Services;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>Armazenamento em memória: o que foi gravado, por chave.</summary>
internal sealed class ArquivosEmMemoria : IArmazenamentoArquivos
{
    public Dictionary<string, byte[]> Gravados { get; } = new(StringComparer.Ordinal);

    public List<string> Apagados { get; } = [];

    public Task<ArquivoArmazenado> SalvarAsync(string chave, Stream conteudo, CancellationToken ct)
    {
        using var destino = new MemoryStream();
        conteudo.CopyTo(destino);
        var bytes = destino.ToArray();
        Gravados[chave] = bytes;
        return Task.FromResult(new ArquivoArmazenado(chave, "application/octet-stream", bytes.Length, TextoHelper.Sha256Hex(bytes)));
    }

    public Task<ArquivoAberto?> AbrirAsync(string chave, CancellationToken ct)
        => Task.FromResult(Gravados.TryGetValue(chave, out var bytes)
            ? new ArquivoAberto(new MemoryStream(bytes, writable: false), "application/octet-stream", bytes.Length)
            : null);

    public Task ApagarAsync(string chave, CancellationToken ct)
    {
        Apagados.Add(chave);
        Gravados.Remove(chave);
        return Task.CompletedTask;
    }

    public Task<bool> EstaDisponivelAsync(CancellationToken ct) => Task.FromResult(true);
}

/// <summary>A tabela <c>template_imagem</c> em memória.</summary>
internal sealed class ImagensEmMemoria : IImagemDeTemplateRepositorio
{
    public List<ImagemDeTemplate> Linhas { get; } = [];

    public Task<IReadOnlyList<ImagemDeTemplate>> ListarAsync(long templateId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<ImagemDeTemplate>>([.. Linhas.Where(i => i.TemplateId == templateId)]);

    public Task<ImagemDeTemplate?> ObterAsync(long templateId, Guid imagemId, CancellationToken ct)
        => Task.FromResult(Linhas.SingleOrDefault(i => i.TemplateId == templateId && i.ImagemId == imagemId));

    public void Adicionar(ImagemDeTemplate imagem) => Linhas.Add(imagem);

    public void Remover(ImagemDeTemplate imagem) => Linhas.Remove(imagem);
}

/// <summary>Repositórios e contexto falsos em volta de um cliente.</summary>
internal sealed class Falsos
{
    public static readonly Guid Cliente = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public ITemplateRepositorio Templates { get; } = Substitute.For<ITemplateRepositorio>();

    public IVersaoLayoutRepositorio Layouts { get; } = Substitute.For<IVersaoLayoutRepositorio>();

    public IPosicaoRepositorio Posicoes { get; } = Substitute.For<IPosicaoRepositorio>();

    public IClienteAtual Clientes { get; } = Substitute.For<IClienteAtual>();

    public IRegistroAuditoria Auditoria { get; } = Substitute.For<IRegistroAuditoria>();

    public IContextoAtual Contexto { get; } = Substitute.For<IContextoAtual>();

    public IConsultaAvaliacoes Avaliacoes { get; } = Substitute.For<IConsultaAvaliacoes>();

    public IUnidadeDeTrabalho Unidade { get; } = Substitute.For<IUnidadeDeTrabalho>();

    public IFilaJobs Fila { get; } = Substitute.For<IFilaJobs>();

    public ArquivosEmMemoria Arquivos { get; } = new();

    public ImagensEmMemoria Imagens { get; } = new();

    public Falsos()
    {
        Contexto.TenantId.Returns(1L);
        Contexto.Usuario.Returns(new UsuarioAtual(9, Guid.NewGuid(), Perfil.AdminCliente, 1, "jti"));
        Clientes.ObterAsync(Arg.Any<CancellationToken>()).Returns(new ClienteAtivo(Cliente, "cliente"));
        Posicoes.ListarAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns([]);
        Layouts.ListarAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    public AcessoTemplates Acesso => new(Templates, Layouts, Clientes, Auditoria, Contexto);

    /// <summary>Registra o template com id interno, como se viesse do banco.</summary>
    public Template Com(Template template, long id)
    {
        typeof(Entidade).GetProperty(nameof(Entidade.Id))!.SetValue(template, id);
        Templates.ObterAsync(template.PublicId, Arg.Any<CancellationToken>()).Returns(template);
        Templates.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns(template);
        return template;
    }
}
