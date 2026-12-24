using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Templates.Application.Services;

/// <summary>
/// Uma importação com recuperação por vez no processo (research R10): é <b>singleton</b>, e com uma só instância da API
/// isso basta.
/// </summary>
public sealed class SemaforoDeImportacao : IDisposable
{
    private readonly SemaphoreSlim _vaga = new(1, 1);

    /// <summary>Não espera: ocupada, a requisição volta 503 <c>importacao-em-andamento</c>.</summary>
    public IDisposable Reservar() => _vaga.Wait(0) ? new Reserva(_vaga) : throw Erro.ImportacaoEmAndamento();

    public void Dispose() => _vaga.Dispose();

    private sealed class Reserva(SemaphoreSlim vaga) : IDisposable
    {
        public void Dispose() => vaga.Release();
    }
}
