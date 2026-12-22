namespace SistemaCorrecao.Compartilhado.Auditoria;

public static class TiposAuditoria
{
    public const string Login = "login";
    public const string LoginFalhou = "login-falhou";
    public const string TrocaCliente = "troca-cliente";
    public const string AcessoNegado = "acesso-negado";
    public const string RefreshReutilizado = "refresh-reutilizado";
    public const string Criacao = "criacao";
    public const string Desativacao = "desativacao";
    public const string Reativacao = "reativacao";
    public const string Alteracao = "alteracao";
    public const string Remocao = "remocao";
    public const string RedefinicaoSenha = "redefinicao-senha";
    public const string Reprocessamento = "reprocessamento";

    // Piloto (contrato, 1.6). O texto do evento nunca leva nome de aluno nem conteúdo de QR.
    public const string ImportacaoConfirmada = "importacao-confirmada";
    public const string TrocaDeMatricula = "troca-matricula";
    public const string PublicacaoDeLayout = "publicacao-layout";
    public const string Calibracao = "calibracao";
    public const string AtivacaoDeTemplate = "ativacao-template";
    public const string ArquivamentoDeTemplate = "arquivamento-template";
    public const string CargaInicialDeTemplates = "carga-inicial";
    public const string TransicaoDeSimulado = "transicao-simulado";
    public const string EdicaoDeGabarito = "edicao-gabarito";
    public const string GeracaoDeDocumentos = "geracao-documentos";
    public const string DownloadDeDocumento = "download-documento";
    public const string DownloadDeCsv = "download-csv";
    public const string EnvioDeLote = "envio-lote";
    public const string DecisaoDeRevisao = "decisao-revisao";
    public const string IdentificacaoManual = "identificacao-manual";
    public const string DescarteDeCartao = "descarte-cartao";
    public const string TrocaDeCartaoValido = "troca-cartao-valido";
}

public sealed record EventoAuditoria(
    string Tipo,
    long? UsuarioId = null,
    long? EmpresaId = null,
    long? ClienteId = null,
    string? Email = null,
    string? Detalhe = null);

/// <summary>Grava o evento imediatamente, fora da unidade de trabalho da requisição.</summary>
public interface IRegistroAuditoria
{
    Task RegistrarAsync(EventoAuditoria evento, CancellationToken ct);
}
