namespace SistemaCorrecao.Testes.Integracao.Apoio;

/// <summary>
/// Rotas que os testes de um módulo cobrem contra acesso alheio. Cada módulo declara as suas numa
/// subclasse na própria pasta; a bateria de isolamento exige que toda rota da API apareça em alguma.
/// </summary>
public abstract class CoberturaDeRotas
{
    /// <summary>No formato <c>GET modulo/{id}</c>, sem o <c>api/v1/</c>, como no modelo da rota.</summary>
    public abstract IReadOnlyList<string> Rotas { get; }

    /// <summary>Das <see cref="Rotas"/>, as anônimas por contrato.</summary>
    public virtual IReadOnlyList<string> Anonimas => [];

    public static IEnumerable<CoberturaDeRotas> DosModulos()
        => typeof(CoberturaDeRotas).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && t.IsSubclassOf(typeof(CoberturaDeRotas)))
            .Select(t => (CoberturaDeRotas)Activator.CreateInstance(t)!);
}
