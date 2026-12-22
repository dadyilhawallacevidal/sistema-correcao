using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Contratos;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Tenancy.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Tenancy.Application.Services;

public sealed class LogoService(
    IEmpresaRepositorio empresas,
    IClienteRepositorio clientes,
    IProcessadorLogo processador,
    IArmazenamentoArquivos armazenamento,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IContextoAtual contexto) : ILogoService
{
    public async Task<LogoResponse> EnviarAsync(
        DonoDaLogo dono,
        Guid id,
        ReadOnlyMemory<byte> conteudo,
        string? tipoDeclarado,
        CancellationToken ct)
    {
        var marca = await ObterParaEscritaAsync(dono, id, ct);
        var logo = processador.Processar(conteudo, tipoDeclarado).ValorOuLancar();

        await armazenamento.SalvarAsync(Chave(dono, marca.PublicId), logo.Conteudo, ct);
        marca.DefinirLogo(new Logo(logo.TipoConteudo, logo.Hash, logo.Conteudo.Length));
        await unidadeDeTrabalho.SalvarAsync(ct);

        var url = dono == DonoDaLogo.Empresa
            ? UrlLogo.Empresa(marca.PublicId, logo.Hash)
            : UrlLogo.Cliente(marca.PublicId, logo.Hash);
        return new LogoResponse(url!);
    }

    public async Task RemoverAsync(DonoDaLogo dono, Guid id, CancellationToken ct)
    {
        var marca = await ObterParaEscritaAsync(dono, id, ct);
        if (marca.LogoHash is null)
        {
            return;
        }

        marca.RemoverLogo();
        await unidadeDeTrabalho.SalvarAsync(ct);
        await armazenamento.ApagarAsync(Chave(dono, marca.PublicId), ct);
    }

    /// <summary>Anônimo de propósito: a tela de login precisa da logo.</summary>
    public async Task<LogoArquivo> ObterAsync(DonoDaLogo dono, Guid id, CancellationToken ct)
    {
        var marca = await ObterAsync(dono, id, escrita: false, ct);
        if (marca is not { LogoHash: { } hash, LogoTipo: { } tipo })
        {
            throw Erro.NaoEncontrado();
        }

        var conteudo = await armazenamento.LerBytesAsync(Chave(dono, marca.PublicId), ct) ?? throw Erro.NaoEncontrado();
        return new LogoArquivo(conteudo, tipo, hash);
    }

    private static string Chave(DonoDaLogo dono, Guid id)
        => dono == DonoDaLogo.Empresa ? $"empresas/{id}/logo" : $"clientes/{id}/logo";

    private async Task<Marca> ObterParaEscritaAsync(DonoDaLogo dono, Guid id, CancellationToken ct)
        => await ObterAsync(dono, id, escrita: true, ct) ?? throw Erro.NaoEncontrado();

    private async Task<Marca?> ObterAsync(DonoDaLogo dono, Guid id, bool escrita, CancellationToken ct)
    {
        if (dono == DonoDaLogo.Empresa)
        {
            var empresa = await empresas.ObterAsync(id, ct);
            return !escrita || PodeEscrever(empresa?.Id) ? empresa : null;
        }

        var cliente = await clientes.ObterAsync(id, ct);
        return !escrita || PodeEscrever(cliente?.EmpresaId) ? cliente : null;
    }

    private bool PodeEscrever(long? empresaId)
        => contexto.Usuario.Perfil == Perfil.AdminGeral || empresaId == contexto.Usuario.EmpresaId;
}

public sealed class IdentidadePublicaService(IEmpresaRepositorio empresas, IClienteRepositorio clientes)
    : IIdentidadePublicaService
{
    public async Task<IdentidadePublicaResponse> ObterAsync(string? dominio, CancellationToken ct)
    {
        var host = TextoHelper.OpcionalMinusculo(dominio)
            ?? throw Erro.Validacao("dominio", "Informe o domínio.");

        var cliente = await clientes.ObterPorDominioAsync(host, ct);
        var empresa = cliente?.Empresa
            ?? await empresas.ObterPorDominioAsync(host, ct)
            ?? throw Erro.DominioDesconhecido();

        return new IdentidadePublicaResponse(
            new MarcaResumo(empresa.PublicId, empresa.Nome, UrlLogo.Empresa(empresa.PublicId, empresa.LogoHash)),
            cliente is null ? null : new MarcaResumo(cliente.PublicId, cliente.Nome, UrlLogo.Cliente(cliente.PublicId, cliente.LogoHash)),
            Tema.Efetivo(cliente?.Tema, empresa.Tema).ToResponse());
    }
}
