using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SistemaCorrecao.Identidade.Application.Portas;

namespace SistemaCorrecao.Identidade.Infra;

public sealed class OpcoesJwt
{
    public const string Secao = "Jwt";
    public const int ChaveMinimaBytes = 32;

    /// <summary>Chave HS256. Vem de variável de ambiente (<c>Jwt__Chave</c>), nunca do repositório.</summary>
    public string Chave { get; set; } = string.Empty;

    public string Emissor { get; set; } = "sistema-correcao";

    public string Audiencia { get; set; } = "sistema-correcao-web";

    public SymmetricSecurityKey ChaveDeAssinatura() => new(Encoding.UTF8.GetBytes(Chave));
}

public sealed class OpcoesSenha
{
    public const string Secao = "Seguranca";

    /// <summary>Iterações do PBKDF2 (contrato: pelo menos 600.000).</summary>
    public int IteracoesHash { get; set; } = 600_000;
}

/// <summary>PBKDF2 do ASP.NET Identity, sem adotar o Identity completo.</summary>
public sealed class HashSenha : IHashSenha
{
    private static readonly object Irrelevante = new();
    private readonly PasswordHasher<object> _hasher;
    private readonly Lazy<string> _ficticio;

    public HashSenha(IOptions<OpcoesSenha> opcoes)
    {
        _hasher = new PasswordHasher<object>(Options.Create(new PasswordHasherOptions
        {
            IterationCount = opcoes.Value.IteracoesHash,
        }));
        _ficticio = new Lazy<string>(() => Gerar(Guid.NewGuid().ToString()));
    }

    public string Gerar(string senha) => _hasher.HashPassword(Irrelevante, senha);

    public bool Verificar(string hash, string senha)
        => _hasher.VerifyHashedPassword(Irrelevante, hash, senha) != PasswordVerificationResult.Failed;

    public void VerificarFicticio(string senha) => Verificar(_ficticio.Value, senha);
}

public sealed class TokenService(IOptions<OpcoesJwt> opcoes, TimeProvider relogio) : ITokenService
{
    public static readonly TimeSpan ValidadeAccess = TimeSpan.FromMinutes(15);

    public AccessEmitido EmitirAccess(DadosAccessToken dados)
    {
        var jwt = opcoes.Value;
        var emissao = DateTime.UnixEpoch.AddSeconds(relogio.GetUtcNow().ToUnixTimeSeconds());
        var expira = emissao.Add(ValidadeAccess);
        var jti = Guid.CreateVersion7().ToString();

        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = dados.UsuarioId.ToString(),
            ["nome"] = dados.Nome,
            ["perfil"] = dados.Perfil.ToString(),
            [JwtRegisteredClaimNames.Jti] = jti,
        };

        if (dados.EmpresaId is { } empresa)
        {
            claims["empresa_id"] = empresa.ToString();
        }

        if (dados.ClienteId is { } cliente)
        {
            claims["cliente_id"] = cliente.ToString();
        }

        if (dados.UnidadeId is { } unidade)
        {
            claims["unidade_id"] = unidade.ToString();
        }

        if (dados.TrocaSenha)
        {
            claims["troca_senha"] = "true";
        }

        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Emissor,
            Audience = jwt.Audiencia,
            Claims = claims,
            IssuedAt = emissao,
            Expires = expira,
            SigningCredentials = new SigningCredentials(jwt.ChaveDeAssinatura(), SecurityAlgorithms.HmacSha256),
        });

        return new AccessEmitido(token, jti, expira);
    }

    public string GerarRefresh() => "r1_" + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
}
