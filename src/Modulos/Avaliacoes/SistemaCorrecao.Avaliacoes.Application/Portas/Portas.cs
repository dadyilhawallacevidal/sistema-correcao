using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Avaliacoes.Application.Portas;

public sealed record ModeloDeImpressao(byte[] Master, int Largura, int Altura, IReadOnlyList<PosicaoRef> Posicoes);

public sealed record CartaoImpresso(string ConteudoQr, string Nome, string Matricula, string Turma, string Unidade);

public sealed record CabecalhoDaLista(
    string Simulado, int Codigo, DateOnly Inicio, DateOnly Fim, string Turma, string Turno, string Unidade);

public sealed record AlunoDaLista(string Matricula, string Nome);

public sealed record DocumentoGerado(byte[] Conteudo, int Paginas);

/// <summary>Os PDFs do simulado.</summary>
public interface IGeradorDeDocumentos
{
    /// <summary>Uma página por cartão, na ordem recebida.</summary>
    DocumentoGerado Cartoes(ModeloDeImpressao modelo, IReadOnlyList<CartaoImpresso> cartoes);

    DocumentoGerado ListaDePresenca(CabecalhoDaLista cabecalho, IReadOnlyList<AlunoDaLista> alunos);
}

/// <summary>Nomes para o histórico do gabarito (não há porta de Identidade para isso).</summary>
public interface INomesDeUsuarios
{
    Task<IReadOnlyDictionary<long, string>> ObterAsync(IReadOnlyCollection<long> ids, CancellationToken ct);
}

/// <summary>Id público do cliente ativo, que vai nas chaves de arquivo.</summary>
public interface IClienteAtual
{
    Task<Guid> PublicIdAsync(CancellationToken ct);
}
