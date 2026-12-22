using System.Globalization;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain.Helpers;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Cadastros.Domain;

/// <summary>Uma linha da planilha já separada pelos campos do mapeamento.</summary>
public sealed record DadosDaLinha(
    int Linha,
    string? Matricula,
    string? Nome,
    string? DataNascimento,
    string? Unidade,
    string? Turma,
    string? Serie,
    string? Turno,
    string? Situacao);

public sealed record UnidadeParaImportacao(long Id, string Nome, string? CodigoInep);

public sealed record TurmaParaImportacao(long Id, long UnidadeId, string Serie, string Nome, Turno Turno);

public sealed record AlunoExistente(long Id, long UnidadeId);

/// <summary>Os cadastros contra os quais a planilha é conferida.</summary>
/// <param name="Unidades">Unidades ativas que o escopo alcança.</param>
/// <param name="Turmas">Turmas ativas do ano letivo nessas unidades.</param>
/// <param name="Existentes">Alunos já cadastrados com as matrículas da planilha (chave sem diferenciar caixa).</param>
/// <param name="AtualizarExistentes">Matrícula já cadastrada atualiza o aluno em vez de dar erro.</param>
/// <param name="UnidadeDoEscopo">Restrição de unidade; aluno de outra unidade é erro.</param>
/// <param name="Hoje">Limite da data de nascimento.</param>
public sealed record ContextoDaAnalise(
    IReadOnlyList<UnidadeParaImportacao> Unidades,
    IReadOnlyList<TurmaParaImportacao> Turmas,
    IReadOnlyDictionary<string, AlunoExistente> Existentes,
    bool AtualizarExistentes,
    long? UnidadeDoEscopo,
    DateOnly Hoje);

public sealed record MensagemDaLinha(string? Campo, string Texto);

public sealed record LinhaAnalisada(
    DadosDaLinha Dados,
    DateOnly? DataNascimento,
    ResultadoLinha Resultado,
    AcaoLinhaImportacao Acao,
    long? AlunoId,
    long? TurmaId,
    IReadOnlyList<MensagemDaLinha> Mensagens);

/// <summary>A conferência "prontas / aviso / erro" (contrato do piloto, item 14). Erro não importa; aviso importa.</summary>
public static class AnaliseDeImportacao
{
    private static readonly string[] FormatosDeData = ["d/M/yyyy", "yyyy-MM-dd"];

    public static IReadOnlyList<LinhaAnalisada> Analisar(IEnumerable<DadosDaLinha> linhas, ContextoDaAnalise contexto)
    {
        var indice = new Indice(contexto);
        var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return [.. linhas.Select(linha => Analisar(linha, contexto, indice, vistas))];
    }

    /// <summary>Situação escrita na planilha; nulo quando não é nenhuma das conhecidas.</summary>
    public static SituacaoAluno? Situacao(string? texto) => Enumerado<SituacaoAluno>(texto);

    private static LinhaAnalisada Analisar(
        DadosDaLinha dados, ContextoDaAnalise contexto, Indice indice, HashSet<string> vistas)
    {
        List<MensagemDaLinha> erros = [];
        List<MensagemDaLinha> avisos = [];
        void Erro(string campo, string texto) => erros.Add(new(campo, texto));
        void Aviso(string campo, string texto) => avisos.Add(new(campo, texto));

        var matricula = dados.Matricula;
        var matriculaBoa = RegrasCadastros.MatriculaValida(matricula);
        if (string.IsNullOrEmpty(matricula))
        {
            Erro("matricula", "Matrícula vazia.");
        }
        else if (!matriculaBoa)
        {
            Erro("matricula", "Matrícula inválida.");
        }
        else if (!vistas.Add(matricula))
        {
            Erro("matricula", "Matrícula repetida no arquivo.");
        }

        if (!RegrasCadastros.NomeDeAlunoValido(dados.Nome))
        {
            Erro("nome", "Nome inválido.");
        }

        var (turma, problema) = indice.Resolver(dados);
        if (problema is not null)
        {
            erros.Add(problema);
        }

        var existente = matriculaBoa ? contexto.Existentes.GetValueOrDefault(matricula!) : null;
        if (existente is not null)
        {
            if (contexto.UnidadeDoEscopo is { } unidade && existente.UnidadeId != unidade)
            {
                Erro("matricula", "Matrícula de aluno de outra unidade.");
            }
            else if (!contexto.AtualizarExistentes)
            {
                Erro("matricula", "Matrícula já cadastrada.");
            }
            else
            {
                Aviso("matricula", "Aluno existente será atualizado.");
            }
        }

        var nascimento = Data(dados.DataNascimento, contexto.Hoje);
        if (!string.IsNullOrEmpty(dados.DataNascimento) && nascimento is null)
        {
            Aviso("dataNascimento", "Data de nascimento inválida: será ignorada.");
        }

        if (!string.IsNullOrEmpty(dados.Situacao) && Situacao(dados.Situacao) is null)
        {
            Aviso("situacao", "Situação desconhecida: entra como Ativo.");
        }

        if (erros.Count > 0)
        {
            return new(dados, nascimento, ResultadoLinha.Erro, AcaoLinhaImportacao.Ignorar, null, turma, erros);
        }

        return new(
            dados,
            nascimento,
            avisos.Count > 0 ? ResultadoLinha.Aviso : ResultadoLinha.Pronta,
            existente is null ? AcaoLinhaImportacao.Incluir : AcaoLinhaImportacao.Atualizar,
            existente?.Id,
            turma,
            avisos);
    }

    private static DateOnly? Data(string? texto, DateOnly hoje)
        => DateOnly.TryParseExact(texto, FormatosDeData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data)
            && RegrasCadastros.DataNascimentoValida(data, hoje)
                ? data
                : null;

    /// <summary>Só pelo nome do valor: número na planilha não vira enum.</summary>
    private static T? Enumerado<T>(string? texto)
        where T : struct, Enum
    {
        var chave = TextoComparavelHelper.Chave(texto);
        foreach (var valor in Enum.GetValues<T>())
        {
            if (TextoComparavelHelper.Chave(valor.ToString()) == chave)
            {
                return valor;
            }
        }

        return null;
    }

    /// <summary>Unidades e turmas indexadas pela forma comparável dos textos.</summary>
    private sealed class Indice(ContextoDaAnalise contexto)
    {
        private readonly ILookup<string, UnidadeParaImportacao> _porInep =
            contexto.Unidades.Where(u => u.CodigoInep is not null).ToLookup(u => u.CodigoInep!);

        private readonly ILookup<string, UnidadeParaImportacao> _porNome =
            contexto.Unidades.ToLookup(u => TextoComparavelHelper.Chave(u.Nome));

        private readonly ILookup<(long, Turno, string, string), TurmaParaImportacao> _turmas = contexto.Turmas.ToLookup(
            t => (t.UnidadeId, t.Turno, TextoComparavelHelper.Chave(t.Serie), TextoComparavelHelper.Chave(t.Nome)));

        public (long? Turma, MensagemDaLinha? Problema) Resolver(DadosDaLinha dados)
        {
            var porInep = dados.Unidade is null ? [] : _porInep[dados.Unidade].ToList();
            var unidades = porInep.Count > 0
                ? porInep
                : Desempatar([.. _porNome[TextoComparavelHelper.Chave(dados.Unidade)]], u => Igual(u.Nome, dados.Unidade));
            if (unidades.Count != 1)
            {
                return (null, new("unidade", unidades.Count == 0
                    ? "Unidade inexistente ou fora do seu acesso."
                    : "Há mais de uma unidade com esse nome; use o código INEP."));
            }

            var turmas = Enumerado<Turno>(dados.Turno) is { } turno
                ? Desempatar(
                    [.. _turmas[(unidades[0].Id, turno,
                        TextoComparavelHelper.Chave(dados.Serie), TextoComparavelHelper.Chave(dados.Turma))]],
                    t => Igual(t.Serie, dados.Serie) && Igual(t.Nome, dados.Turma))
                : [];
            return turmas.Count == 1
                ? (turmas[0].Id, null)
                : (null, new("turma", turmas.Count == 0 ? "Turma não cadastrada." : "Há mais de uma turma que corresponde."));
        }

        private static bool Igual(string cadastro, string? planilha)
            => string.Equals(cadastro, planilha, StringComparison.OrdinalIgnoreCase);

        /// <summary>Vários iguais sem acento: fica o que é igual com acento, se for um só.</summary>
        private static List<T> Desempatar<T>(List<T> candidatos, Func<T, bool> exato)
        {
            if (candidatos.Count < 2)
            {
                return candidatos;
            }

            var exatos = candidatos.Where(exato).ToList();
            return exatos.Count == 1 ? exatos : candidatos;
        }
    }
}
