using System.Security.Cryptography;

namespace SistemaCorrecao.Identidade.Domain;

public static class PoliticaSenha
{
    public const int Minimo = 10;
    public const int Maximo = 128;

    // Sem caracteres ambíguos (0/O, 1/l/I): a senha temporária é copiada à mão.
    private const string Maiusculas = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Minusculas = "abcdefghijkmnpqrstuvwxyz";
    private const string Digitos = "23456789";

    public static IReadOnlyList<string> Validar(string? senha, string email, string? senhaAtual)
    {
        List<string> falhas = [];
        senha ??= string.Empty;

        if (senha.Length is < Minimo or > Maximo)
        {
            falhas.Add($"A senha deve ter de {Minimo} a {Maximo} caracteres.");
        }

        if (!senha.Any(char.IsUpper) || !senha.Any(char.IsLower) || !senha.Any(char.IsDigit))
        {
            falhas.Add("A senha deve ter letra maiúscula, letra minúscula e dígito.");
        }

        if (string.Equals(senha, email, StringComparison.OrdinalIgnoreCase))
        {
            falhas.Add("A senha não pode ser igual ao e-mail.");
        }

        if (senhaAtual is not null && senha == senhaAtual)
        {
            falhas.Add("A nova senha deve ser diferente da atual.");
        }

        return falhas;
    }

    /// <summary>Senha temporária aleatória no formato <c>Tmp-xxxx-xxxx-xxxx</c>.</summary>
    public static string GerarTemporaria()
    {
        const string todos = Maiusculas + Minusculas + Digitos;
        var caracteres = RandomNumberGenerator.GetItems<char>(todos, 12);

        // Garante as três classes, em posições distintas sorteadas.
        var posicoes = Enumerable.Range(0, caracteres.Length).ToArray();
        RandomNumberGenerator.Shuffle(posicoes.AsSpan());
        caracteres[posicoes[0]] = RandomNumberGenerator.GetItems<char>(Maiusculas, 1)[0];
        caracteres[posicoes[1]] = RandomNumberGenerator.GetItems<char>(Minusculas, 1)[0];
        caracteres[posicoes[2]] = RandomNumberGenerator.GetItems<char>(Digitos, 1)[0];

        var texto = new string(caracteres);
        return $"Tmp-{texto[..4]}-{texto[4..8]}-{texto[8..]}";
    }
}
