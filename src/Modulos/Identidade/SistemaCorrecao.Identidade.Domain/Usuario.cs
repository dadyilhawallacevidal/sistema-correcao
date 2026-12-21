using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Identidade.Domain;

public sealed class Usuario : Entidade
{
    public const int NomeMinimo = 3;
    public const int NomeMaximo = 150;
    public const int EmailMaximo = 254;

    public Usuario(long? empresaId, string nome, string email, Perfil perfil, string senhaHash)
    {
        if (perfil == Perfil.AdminGeral && empresaId is not null)
        {
            throw Erro.Validacao("empresaId", "O administrador da plataforma não pertence a uma empresa.");
        }

        if (perfil != Perfil.AdminGeral && empresaId is null)
        {
            throw Erro.Validacao("empresaId", "Informe a empresa do usuário.");
        }

        EmpresaId = empresaId;
        Perfil = perfil;
        SenhaHash = senhaHash;
        TrocaSenhaObrigatoria = true;
        AtualizarDados(nome, email);
    }

    private Usuario()
    {
    }

    public long? EmpresaId { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public Perfil Perfil { get; private set; }

    public string SenhaHash { get; private set; } = string.Empty;

    public bool TrocaSenhaObrigatoria { get; private set; }

    public bool Ativo { get; private set; } = true;

    public DateTime? UltimoAcessoEm { get; private set; }

    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();

    public void AtualizarDados(string nome, string email)
    {
        var nomeAjustado = nome.Trim();
        if (nomeAjustado.Length is < NomeMinimo or > NomeMaximo)
        {
            throw Erro.Validacao("nome", $"O nome deve ter entre {NomeMinimo} e {NomeMaximo} caracteres.");
        }

        Nome = nomeAjustado;
        Email = NormalizarEmail(email);
    }

    /// <summary>Promover a AdminGeral solta a empresa; o caminho inverso não existe (empresa é imutável).</summary>
    public void AlterarPerfil(Perfil novo)
    {
        if (novo == Perfil.AdminGeral)
        {
            EmpresaId = null;
        }
        else if (EmpresaId is null)
        {
            throw Erro.Validacao("perfil", "Um administrador da plataforma não pode receber outro perfil.");
        }

        Perfil = novo;
    }

    public void Ativar() => Ativo = true;

    public void Desativar() => Ativo = false;

    public void DefinirSenhaTemporaria(string hash) => (SenhaHash, TrocaSenhaObrigatoria) = (hash, true);

    public void DefinirSenha(string hash) => (SenhaHash, TrocaSenhaObrigatoria) = (hash, false);

    public void RegistrarAcesso(DateTime agora) => UltimoAcessoEm = agora;
}
