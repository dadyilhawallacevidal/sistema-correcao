using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;

namespace SistemaCorrecao.Tenancy.Domain;

public sealed record Logo(string Tipo, string Hash, int Tamanho);

/// <summary>Base de empresa e cliente: identidade de marca e logo.</summary>
public abstract class Marca : Entidade
{
    public string Nome { get; protected set; } = string.Empty;

    public string Slug { get; protected set; } = string.Empty;

    public string? Dominio { get; protected set; }

    public string? CorPrimaria { get; protected set; }

    public string? CorSecundaria { get; protected set; }

    public string? LogoTipo { get; private set; }

    public string? LogoHash { get; private set; }

    public int? LogoTamanho { get; private set; }

    public bool Ativo { get; private set; } = true;

    public Tema Tema => new(CorPrimaria, CorSecundaria);

    public void Ativar() => Ativo = true;

    public void Desativar() => Ativo = false;

    public void DefinirLogo(Logo logo) => (LogoTipo, LogoHash, LogoTamanho) = (logo.Tipo, logo.Hash, logo.Tamanho);

    public void RemoverLogo() => (LogoTipo, LogoHash, LogoTamanho) = (null, null, null);

    protected void DefinirIdentidade(string nome, string? dominio, Tema tema)
    {
        var temaValidado = RegrasTenancy.ExigirTema(tema);
        Nome = RegrasTenancy.ExigirNome(nome);
        Dominio = RegrasTenancy.ExigirDominio(dominio);
        CorPrimaria = temaValidado.CorPrimaria;
        CorSecundaria = temaValidado.CorSecundaria;
    }
}

public sealed class Empresa : Marca
{
    public Empresa(string nome, string slug, string? dominio, string? emailRemetente, Tema tema)
    {
        Slug = RegrasTenancy.ExigirSlug(slug);
        Atualizar(nome, dominio, emailRemetente, tema);
    }

    private Empresa()
    {
    }

    public string? EmailRemetente { get; private set; }

    public void Atualizar(string nome, string? dominio, string? emailRemetente, Tema tema)
    {
        DefinirIdentidade(nome, dominio, tema);
        EmailRemetente = TextoHelper.OpcionalMinusculo(emailRemetente);
    }
}

public sealed class Cliente : Marca
{
    public Cliente(long empresaId, string nome, string slug, string? dominio, Tema tema)
    {
        EmpresaId = empresaId;
        Slug = RegrasTenancy.ExigirSlug(slug);
        Atualizar(nome, dominio, tema);
    }

    private Cliente()
    {
    }

    public long EmpresaId { get; private set; }

    public Empresa? Empresa { get; private set; }

    public void Atualizar(string nome, string? dominio, Tema tema) => DefinirIdentidade(nome, dominio, tema);
}

public sealed class Unidade : Entidade, IDeTenant
{
    public Unidade(long tenantId, string nome, string? codigoInep, string? distrito)
    {
        TenantId = tenantId;
        Atualizar(nome, codigoInep, distrito);
    }

    private Unidade()
    {
    }

    public long TenantId { get; private set; }

    /// <summary>Sequencial por cliente, atribuído na criação; é o número da unidade no QR.</summary>
    public int Codigo { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public string? CodigoInep { get; private set; }

    public string? Distrito { get; private set; }

    public bool Ativo { get; private set; } = true;

    public void AtribuirCodigo(int codigo)
    {
        if (Codigo != 0)
        {
            throw new InvalidOperationException("A unidade já tem código.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(codigo);
        Codigo = codigo;
    }

    /// <summary>Representação completa: opcional ausente vira nulo.</summary>
    public void Atualizar(string nome, string? codigoInep, string? distrito)
    {
        var inep = TextoHelper.Opcional(codigoInep);
        if (inep is not null && !RegrasTenancy.InepValido(inep))
        {
            throw Erro.Validacao("codigoInep", "O código INEP deve ter 8 dígitos.");
        }

        var bairro = TextoHelper.Opcional(distrito);
        if (bairro?.Length > RegrasTenancy.DistritoMaximo)
        {
            throw Erro.Validacao("distrito", "O distrito deve ter no máximo 100 caracteres.");
        }

        Nome = RegrasTenancy.ExigirNome(nome);
        CodigoInep = inep;
        Distrito = bairro;
    }

    public void Ativar() => Ativo = true;

    public void Desativar() => Ativo = false;
}
