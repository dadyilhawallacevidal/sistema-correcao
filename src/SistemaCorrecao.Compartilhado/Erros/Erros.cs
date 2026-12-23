namespace SistemaCorrecao.Compartilhado.Erros;

/// <summary>Erro previsto de aplicação; a API o converte em ProblemDetails.</summary>
public sealed class ErroAplicacaoException : Exception
{
    internal ErroAplicacaoException(
        int status,
        string codigo,
        string titulo,
        string? detalhe = null,
        IReadOnlyDictionary<string, string[]>? errors = null,
        TimeSpan? tentarNovamenteEm = null)
        : base(detalhe ?? titulo)
    {
        Status = status;
        Codigo = codigo;
        Titulo = titulo;
        Detalhe = detalhe;
        Errors = errors;
        TentarNovamenteEm = tentarNovamenteEm;
    }

    public int Status { get; }

    public string Codigo { get; }

    public string Titulo { get; }

    public string? Detalhe { get; }

    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    public TimeSpan? TentarNovamenteEm { get; }
}

/// <summary>Fábrica dos erros do contrato (seção 1.4).</summary>
public static class Erro
{
    public const string TituloValidacao = "Um ou mais campos são inválidos.";

    public static ErroAplicacaoException Validacao(IReadOnlyDictionary<string, string[]> errors)
        => new(400, "validacao", TituloValidacao, errors: errors);

    public static ErroAplicacaoException Validacao(string campo, string mensagem)
        => Validacao(new Dictionary<string, string[]> { [campo] = [mensagem] });

    public static ErroAplicacaoException RequisicaoInvalida(string detalhe)
        => new(400, "requisicao-invalida", "Requisição inválida.", detalhe);

    public static ErroAplicacaoException NaoAutenticado()
        => new(401, "nao-autenticado", "Autenticação necessária.");

    public static ErroAplicacaoException CredenciaisInvalidas()
        => new(401, "credenciais-invalidas", "E-mail ou senha inválidos.");

    public static ErroAplicacaoException RefreshInvalido()
        => new(401, "refresh-invalido", "Sessão expirada ou inválida.");

    public static ErroAplicacaoException AcessoNegado(string? detalhe = null)
        => new(403, "acesso-negado", "Acesso negado.", detalhe);

    public static ErroAplicacaoException ClienteAtivoObrigatorio()
        => new(403, "cliente-ativo-obrigatorio", "Selecione um cliente para continuar.");

    public static ErroAplicacaoException ClienteNaoPermitido()
        => new(403, "cliente-nao-permitido", "Cliente não permitido.");

    public static ErroAplicacaoException TrocaSenhaObrigatoria()
        => new(403, "troca-senha-obrigatoria", "Troque a senha temporária para continuar.");

    public static ErroAplicacaoException EmpresaInativa()
        => new(403, "empresa-inativa", "A empresa está inativa.");

    public static ErroAplicacaoException UsuarioInativo()
        => new(403, "usuario-inativo", "O usuário está inativo.");

    public static ErroAplicacaoException NaoEncontrado()
        => new(404, "nao-encontrado", "Recurso não encontrado.");

    public static ErroAplicacaoException DominioDesconhecido()
        => new(404, "dominio-desconhecido", "Domínio desconhecido.");

    public static ErroAplicacaoException Conflito(string detalhe)
        => new(409, "conflito", "A operação conflita com o estado atual.", detalhe);

    public static ErroAplicacaoException Duplicado(string detalhe)
        => new(409, "duplicado", "Registro duplicado.", detalhe);

    /// <summary>Transição ou edição não permitida no estado atual; o título diz o motivo.</summary>
    public static ErroAplicacaoException EstadoInvalido(
        string titulo, string? detalhe = null, IReadOnlyDictionary<string, string[]>? errors = null)
        => new(409, "estado-invalido", titulo, detalhe, errors);

    /// <summary>Cartão desenhado sem estrutura para a leitura se alinhar: a versão não é publicada.</summary>
    public static ErroAplicacaoException AlinhamentoFraco()
        => new(
            409,
            "alinhamento-fraco",
            "O cartão tem pouca estrutura para o alinhamento da leitura.",
            "Inclua uma moldura, uma linha ou um texto no desenho e renderize de novo.");

    /// <summary>A conferência pelo motor reprovou o cartão desenhado; <c>errors.avisos</c> diz por quê.</summary>
    public static ErroAplicacaoException ConferenciaReprovada(IReadOnlyList<string> avisos)
        => new(
            409,
            "conferencia-reprovada",
            "A conferência do cartão reprovou a versão.",
            "Ajuste o fundo, a marca d'água ou as imagens e renderize de novo.",
            new Dictionary<string, string[]> { ["avisos"] = [.. avisos] });

    /// <summary>O template já tem o máximo de imagens.</summary>
    public static ErroAplicacaoException LimiteImagens(int maximo)
        => new(400, "limite-imagens", $"O template já tem {maximo} imagens.", "Apague as que não são usadas.");

    /// <summary>Só uma importação com recuperação de conteúdo por vez no servidor.</summary>
    public static ErroAplicacaoException ImportacaoEmAndamento()
        => new(503, "importacao-em-andamento", "Outra importação está em andamento.", "Tente de novo em instantes.");

    /// <summary>A importação passou do prazo total; nada foi gravado.</summary>
    public static ErroAplicacaoException ImportacaoExpirou()
        => new(503, "importacao-expirou", "A importação demorou demais e foi cancelada.", "Nada mudou. Tente de novo.");

    /// <summary>A geometria do cartão tem um número de letras de código que o cadastro não aceita.</summary>
    public static ErroAplicacaoException CodigoDeficienciaInvalido(string detalhe)
        => new(400, "codigo-deficiencia-invalido", "Código de deficiência incompatível com o cadastro.", detalhe);

    /// <summary>Desativar turma que ainda tem aluno ativo (adendo 1 do piloto).</summary>
    public static ErroAplicacaoException TurmaComAlunos()
        => new(409, "turma-com-alunos", "A turma tem alunos ativos.");

    /// <summary>A operação exige confirmação porque há pendências.</summary>
    public static ErroAplicacaoException Pendencias(string titulo, string? detalhe = null)
        => new(409, "pendencias", titulo, detalhe);

    /// <summary>Upload com limite próprio; o título diz qual.</summary>
    public static ErroAplicacaoException ArquivoGrande(string titulo)
        => new(413, "arquivo-grande", titulo);

    /// <summary>Upload que aceita outros tipos; o título diz quais.</summary>
    public static ErroAplicacaoException TipoNaoSuportado(string titulo)
        => new(415, "tipo-nao-suportado", titulo);

    public static ErroAplicacaoException ArquivoGrande()
        => new(413, "arquivo-grande", "Arquivo acima do limite de 1 MB.");

    /// <summary>Mesmo código do upload: é o único 413 do contrato.</summary>
    public static ErroAplicacaoException CorpoGrande()
        => new(413, "arquivo-grande", "Requisição acima do limite de tamanho.");

    public static ErroAplicacaoException TipoNaoSuportado()
        => new(415, "tipo-nao-suportado", "Tipo de arquivo não suportado. Envie PNG, JPEG ou SVG.");

    public static ErroAplicacaoException ConteudoNaoSuportado()
        => new(415, "tipo-nao-suportado", "Tipo de conteúdo não suportado.");

    public static ErroAplicacaoException MetodoNaoPermitido()
        => new(405, "requisicao-invalida", "Método não permitido.");

    public static ErroAplicacaoException Interno()
        => new(500, "erro-interno", "Erro interno.", "Tente novamente; se persistir, informe o traceId ao suporte.");

    public static ErroAplicacaoException MuitasTentativas(TimeSpan tentarNovamenteEm)
        => new(429, "muitas-tentativas", "Muitas tentativas. Aguarde para tentar novamente.", tentarNovamenteEm: tentarNovamenteEm);
}
