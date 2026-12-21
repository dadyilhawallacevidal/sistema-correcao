namespace SistemaCorrecao.Compartilhado.Resultados;

/// <summary>Resultado de uma operação em que a falha é um caso esperado (ex.: arquivo recusado).</summary>
public sealed class Resultado<T>
{
    private readonly T? _valor;
    private readonly Exception? _erro;

    private Resultado(T? valor, Exception? erro)
    {
        _valor = valor;
        _erro = erro;
    }

    public bool Sucesso => _erro is null;

    public T ValorOuLancar() => _erro is null ? _valor! : throw _erro;

    public Exception? Falha => _erro;

    public static Resultado<T> Ok(T valor) => new(valor, null);

    public static Resultado<T> Erro(Exception erro) => new(default, erro);
}
