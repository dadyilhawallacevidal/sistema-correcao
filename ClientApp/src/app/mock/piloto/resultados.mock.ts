/*
 * Contrato 3.5 (itens 68 a 74) e regras de correção da seção 5. Os participantes
 * e o gabarito vêm dos simulados e da massa de cadastros; aqui ficam só os
 * cartões lidos. Nada de resultado é gravado: tudo é recalculado na consulta.
 */
import {
  ClasseQuestao,
  DisciplinaAluno,
  Distribuicao,
  QuestaoResultado,
  ResultadoAluno,
  ResultadoDetalhe,
  QuestaoResumo,
  ResumoGrupo,
  ResumoSimulado,
  ResumoTurma,
  ResumoUnidade,
  SituacaoResultado,
} from '@features/resultados/models/resultados.model';
import { MockErro, naoEncontrado } from '../mock-erro';
import {
  ArquivoResposta,
  ModuloMock,
  PedidoPiloto,
  agora,
  estadoInvalido,
  paginar,
  por,
} from './apoio-mock';
import { avaliacoesMock } from './avaliacoes.mock';
import { alunosVisiveis, turmasVisiveis } from './cadastros.mock';
import { DATA_PILOTO, IDS_PILOTO } from './base';
import { criarJob, jobsMock } from './jobs.mock';

export interface QuestaoProvaMock {
  numero: number;
  disciplina: string;
  gabarito: string;
  peso: number | null;
  anulada: boolean;
}

export interface CartaoLidoMock {
  simuladoId: string;
  alunoId: string;
  cartaoId: string;
  /** Uma posição por questão: letra, `-` branco, `*` múltipla, `?` pendente. */
  respostas: string;
  flags: string[];
  revisadas: number[];
}

export interface EstadoResultados {
  provas: Record<string, QuestaoProvaMock[]>;
  cartoes: CartaoLidoMock[];
  calculadoEm: Record<string, string>;
}

/** Flags que impedem a correção no template 1.2 (contrato 5.3). */
const FLAGS_QUE_IMPEDEM = ['ausente', 'deficiente', 'abandono', 'transferido'];

export type Correcao = Pick<
  ResultadoDetalhe,
  | 'situacao'
  | 'motivo'
  | 'nota'
  | 'notaMaxima'
  | 'acertos'
  | 'erros'
  | 'brancos'
  | 'rasuras'
  | 'anuladas'
  | 'disciplinas'
  | 'questoes'
>;

/** Duas casas, meio para cima. A entrada já vem multiplicada por 100. */
const duasCasas = (centesimos: number) => Math.round(centesimos + 1e-9) / 100;
const soma = (valores: number[]) => valores.reduce((total, v) => total + v, 0);
/** Soma de pesos com 3 casas sem erro binário. */
const somaPontos = (valores: number[]) => soma(valores.map((v) => Math.round(v * 1000))) / 1000;

function semNota(situacao: SituacaoResultado, motivo: string | null): Correcao {
  return {
    situacao,
    motivo,
    nota: null,
    notaMaxima: null,
    acertos: null,
    erros: null,
    brancos: null,
    rasuras: null,
    anuladas: null,
    disciplinas: [],
    questoes: [],
  };
}

function classificar(q: QuestaoProvaMock, marca: string): ClasseQuestao {
  if (q.anulada) return 'Anulada';
  if (marca === q.gabarito) return 'Acerto';
  if (marca === '-') return 'Branco';
  return marca === '*' ? 'Rasura' : 'Erro';
}

const contar = (questoes: QuestaoResultado[], classe: ClasseQuestao) =>
  questoes.filter((q) => q.classe === classe).length;

export function corrigir(
  prova: QuestaoProvaMock[],
  respostas: string,
  flags: string[] = [],
  revisadas: number[] = [],
): Correcao {
  const impedem = flags.filter((f) => FLAGS_QUE_IMPEDEM.includes(f));
  if (impedem.length) return semNota('NaoCorrigido', impedem.join(', '));
  if (respostas.length !== prova.length) return semNota('Erro', 'gabaritoDivergente');
  if (respostas.includes('?')) return semNota('Pendente', null);

  const comPeso = prova.some((q) => q.peso !== null);
  const vale = (q: QuestaoProvaMock) => (comPeso ? (q.peso ?? 0) : 1);
  const questoes: QuestaoResultado[] = prova.map((q, i) => {
    const marca = respostas[i];
    const classe = classificar(q, marca);
    return {
      numero: q.numero,
      disciplina: q.disciplina,
      resposta: marca === '-' || marca === '*' ? null : marca,
      gabarito: q.gabarito,
      classe,
      peso: q.peso,
      pontos: classe === 'Acerto' || classe === 'Anulada' ? vale(q) : 0,
      revisada: revisadas.includes(q.numero),
    };
  });
  const acertos = contar(questoes, 'Acerto');
  const anuladas = contar(questoes, 'Anulada');
  const pontos = somaPontos(questoes.map((q) => q.pontos));
  const disciplinas: DisciplinaAluno[] = [...new Set(prova.map((q) => q.disciplina))].map(
    (disciplina) => {
      const dela = questoes.filter((q) => q.disciplina === disciplina);
      const obtidos = somaPontos(dela.map((q) => q.pontos));
      const possiveis = somaPontos(prova.filter((q) => q.disciplina === disciplina).map(vale));
      return {
        disciplina,
        nota: possiveis ? duasCasas((1000 * obtidos) / possiveis) : 0,
        acertos: contar(dela, 'Acerto'),
        erros: contar(dela, 'Erro'),
        brancos: contar(dela, 'Branco'),
        rasuras: contar(dela, 'Rasura'),
        anuladas: contar(dela, 'Anulada'),
        pontos: obtidos,
        pontosPossiveis: possiveis,
      };
    },
  );
  return {
    situacao: 'Corrigido',
    motivo: null,
    nota: comPeso
      ? duasCasas(pontos * 100)
      : duasCasas((1000 * (acertos + anuladas)) / prova.length),
    notaMaxima: comPeso ? somaPontos(prova.map(vale)) : 10,
    acertos,
    erros: contar(questoes, 'Erro'),
    brancos: contar(questoes, 'Branco'),
    rasuras: contar(questoes, 'Rasura'),
    anuladas,
    disciplinas,
    questoes,
  };
}

/** Média de duas casas; `null` sem valores. */
export function media(valores: number[]): number | null {
  if (!valores.length) return null;
  return duasCasas(soma(valores.map((v) => Math.round(v * 100))) / valores.length);
}

/* ---------- semente ---------- */

/** Mesmo gabarito semeado pelo módulo Avaliações (A–D em ciclo), usado se ele faltar. */
const GABARITO = 'ABCD'.repeat(11);

const PROVA_44: QuestaoProvaMock[] = [...GABARITO].map((gabarito, i) => ({
  numero: i + 1,
  disciplina: i < 22 ? 'Língua Portuguesa' : 'Matemática',
  gabarito,
  peso: null,
  anulada: false,
}));

function respostasDe(erros: number[], brancos: number[], multiplas: number[] = []): string {
  return [...GABARITO]
    .map((certa, i) => {
      const numero = i + 1;
      if (brancos.includes(numero)) return '-';
      if (multiplas.includes(numero)) return '*';
      return erros.includes(numero) ? (certa === 'A' ? 'B' : 'A') : certa;
    })
    .join('');
}

function semear(): EstadoResultados {
  // Mesmos ids dos cartões destes alunos no lote semeado pelo módulo Leitura.
  const cartao = (
    n: number,
    alunoId: string,
    respostas: string,
    flags: string[] = [],
    revisadas: number[] = [],
  ): CartaoLidoMock => ({
    simuladoId: IDS_PILOTO.simulado7,
    alunoId,
    cartaoId: `0193f5a0-0000-7000-a000-${String(6000 + n).padStart(12, '0')}`,
    respostas,
    flags,
    revisadas,
  });
  return {
    provas: { [IDS_PILOTO.simulado7]: PROVA_44 },
    cartoes: [
      // Ana: 30 de 44 = 6,82, a nota dos exemplos do contrato.
      cartao(
        2,
        IDS_PILOTO.alunoAna,
        respostasDe([5, 8, 11, 14, 17, 24, 27, 30, 33, 36, 39, 42], [20, 44]),
        [],
        [17],
      ),
      cartao(1, IDS_PILOTO.alunoBruno, respostasDe([7, 19, 25, 31, 37, 41], [22], [40])),
      // Fora das turmas do simulado: entra como participante pelo cartão lido (4.2, passo 6).
      cartao(3, IDS_PILOTO.alunoCarla, '-'.repeat(GABARITO.length), ['ausente']),
    ],
    calculadoEm: { [IDS_PILOTO.simulado7]: DATA_PILOTO },
  };
}

/* ---------- consultas ---------- */

type Pedido = PedidoPiloto<EstadoResultados>;

interface Participante {
  alunoId: string;
  matricula: string;
  nome: string;
  turmaId: string;
  turmaNome: string;
  unidadeId: string;
  unidadeNome: string;
  cartaoId: string | null;
  flags: string[];
  correcao: Correcao;
}

function simuladoDoPedido(p: Pedido) {
  const simulado = p
    .estadoDe(avaliacoesMock)
    .simulados.find((s) => s.id === p.ids[0] && s.clienteId === p.ator.clienteId);
  if (!simulado) throw naoEncontrado();
  return simulado;
}

/** Gabarito atual do simulado, para que edições e anulações apareçam nos resultados. */
function provaDe(p: Pedido): QuestaoProvaMock[] {
  const simulado = simuladoDoPedido(p) as { prova?: { questoes: unknown[] } | null };
  return (
    (simulado.prova?.questoes as QuestaoProvaMock[] | undefined) ?? p.estado.provas[p.ids[0]] ?? []
  );
}

/** Participantes visíveis ao ator; fora do escopo de unidade, 404. */
function participantes(p: Pedido): Participante[] {
  const simulado = simuladoDoPedido(p);
  const turmas = new Map(turmasVisiveis(p).map((t) => [t.id, t]));
  const doSimulado = new Set(simulado.turmas.map((t) => t.id));
  const cartoes = new Map(
    p.estado.cartoes.filter((c) => c.simuladoId === simulado.id).map((c) => [c.alunoId, c]),
  );
  const alunos = alunosVisiveis(p).filter(
    (a) =>
      cartoes.has(a.id) ||
      (doSimulado.has(a.turmaId) && a.situacao !== 'Transferido' && a.situacao !== 'Abandono'),
  );
  if (p.ator.unidadeId && !alunos.length && !simulado.turmas.some((t) => turmas.has(t.id))) {
    throw naoEncontrado();
  }
  // Rascunho não tem resultados (contrato 2.1).
  if (simulado.situacao === 'Rascunho') return [];
  const prova = provaDe(p);
  return alunos.map((a) => {
    const turma = turmas.get(a.turmaId)!;
    const cartao = cartoes.get(a.id);
    return {
      alunoId: a.id,
      matricula: a.matricula,
      nome: a.nome,
      turmaId: turma.id,
      turmaNome: `${turma.serie} ${turma.nome}`,
      unidadeId: turma.unidadeId,
      unidadeNome: turma.unidadeNome,
      cartaoId: cartao?.cartaoId ?? null,
      flags: cartao?.flags ?? [],
      correcao: cartao
        ? corrigir(prova, cartao.respostas, cartao.flags, cartao.revisadas)
        : semNota('SemCartao', null),
    };
  });
}

function filtrados(p: Pedido): Participante[] {
  const unidadeId = p.params.get('unidadeId');
  const turmaId = p.params.get('turmaId');
  const situacao = p.params.get('situacao');
  return participantes(p).filter(
    (a) =>
      (!unidadeId || a.unidadeId === unidadeId) &&
      (!turmaId || a.turmaId === turmaId) &&
      (!situacao || a.correcao.situacao === situacao),
  );
}

const linha = ({ correcao, ...a }: Participante): ResultadoAluno => {
  const { questoes: _q, motivo, ...desempenho } = correcao;
  return {
    alunoId: a.alunoId,
    matricula: a.matricula,
    nome: a.nome,
    turmaNome: a.turmaNome,
    cartaoId: a.cartaoId,
    motivo: motivo ?? null,
    ...desempenho,
  };
};

/**
 * Sem valor fica no fim nos dois sentidos, como no backend. Na ordem decrescente
 * `paginar` chama `comparar(b, a)`, então o substituto de `null` se inverte.
 */
function porValor<T>(params: URLSearchParams, valor: (item: T) => number | null) {
  const vazio = params.get('ordenar')?.startsWith('-') ? -Infinity : Infinity;
  return (a: T, b: T) => (valor(a) ?? vazio) - (valor(b) ?? vazio) || 0;
}

const porNomeDoAluno = (a: { nome: string; matricula: string }, b: typeof a) =>
  a.nome.localeCompare(b.nome, 'pt-BR') || a.matricula.localeCompare(b.matricula);

const faixaDe = (c: Correcao) => Math.min(4, Math.floor((c.nota! / c.notaMaxima!) * 5 + 1e-9));

const corrigidosDe = (itens: Participante[]) =>
  itens.filter((a) => a.correcao.situacao === 'Corrigido').map((a) => a.correcao);

function agregado(nome: string, itens: Participante[]): ResumoGrupo {
  const corrigidos = corrigidosDe(itens);
  const distribuicao: Distribuicao = [0, 0, 0, 0, 0];
  for (const c of corrigidos) distribuicao[faixaDe(c)]++;
  const disciplinas = [
    ...new Set(corrigidos.flatMap((c) => c.disciplinas.map((d) => d.disciplina))),
  ];
  return {
    nome,
    participantes: itens.length,
    corrigidos: corrigidos.length,
    media: media(corrigidos.map((c) => c.nota!)),
    distribuicao,
    disciplinas: disciplinas.map((disciplina) => ({
      disciplina,
      media: media(
        corrigidos.flatMap((c) =>
          c.disciplinas.filter((d) => d.disciplina === disciplina).map((d) => d.nota),
        ),
      ),
    })),
  };
}

/** Todas as questões da prova, mesmo sem nenhum cartão corrigido. */
function acertoPorQuestao(prova: QuestaoProvaMock[], corrigidos: Correcao[]): QuestaoResumo[] {
  return prova.map((q, i) => {
    const classes = corrigidos.map((c) => c.questoes[i].classe);
    const conta = (...quais: ClasseQuestao[]) => classes.filter((c) => quais.includes(c)).length;
    const acertos = conta('Acerto', 'Anulada');
    return {
      numero: q.numero,
      disciplina: q.disciplina,
      gabarito: q.gabarito || null,
      acertos,
      erros: conta('Erro'),
      brancos: conta('Branco'),
      rasuras: conta('Rasura'),
      percentualAcerto: corrigidos.length ? duasCasas((10000 * acertos) / corrigidos.length) : null,
      anulada: q.anulada,
    };
  });
}

const recalculando = (p: Pedido, simuladoId: string) =>
  p
    .estadoDe(jobsMock)
    .jobs.find(
      (j) =>
        j.tipo === 'CorrigirSimulado' &&
        j.clienteId === p.ator.clienteId &&
        j.referencia?.id === simuladoId &&
        (j.estado === 'NaFila' || j.estado === 'Processando'),
    );

function resumo(p: Pedido): ResumoSimulado {
  const itens = filtrados(p);
  const simulado = simuladoDoPedido(p);
  const prova = provaDe(p);
  const comPeso = prova.some((q) => q.peso !== null);
  const { nome: _n, ...geral } = agregado('', itens);
  const notas = corrigidosDe(itens).map((c) => c.nota!);
  const com = (situacao: SituacaoResultado) =>
    itens.filter((a) => a.correcao.situacao === situacao).length;
  return {
    ...geral,
    naoCorrigidos: com('NaoCorrigido'),
    pendentes: com('Pendente'),
    semCartao: com('SemCartao'),
    erros: com('Erro'),
    menor: notas.length ? Math.min(...notas) : null,
    maior: notas.length ? Math.max(...notas) : null,
    notaMaxima: !prova.length ? null : comPeso ? somaPontos(prova.map((q) => q.peso ?? 0)) : 10,
    // Para quem é de unidade, só as pendências das turmas visíveis.
    pendencias: p.ator.unidadeId
      ? { revisao: com('Pendente'), alertas: 0, erros: com('Erro') }
      : simulado.pendencias,
    recalculando: !!recalculando(p, simulado.id),
    questoes: acertoPorQuestao(prova, corrigidosDe(itens)),
  };
}

function agrupar(itens: Participante[], chave: 'turmaId' | 'unidadeId'): Participante[][] {
  return [...new Set(itens.map((a) => a[chave]))].map((id) => itens.filter((a) => a[chave] === id));
}

const paginarGrupos = <T extends ResumoGrupo>(grupos: T[], params: URLSearchParams) =>
  paginar(
    [...grupos].sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR')),
    params,
    {
      texto: (g) => [g.nome],
      ordenacao: {
        nome: por<T>('nome'),
        media: porValor<T>(params, (g) => g.media),
      },
      padrao: 'nome',
    },
  );

/* ---------- CSV ---------- */

function celula(valor: string | number | null): string {
  let texto = typeof valor === 'number' ? String(valor).replace('.', ',') : String(valor ?? '');
  if (/^[=+\-@]/.test(texto)) texto = `'${texto}`;
  return /[;"\r\n]/.test(texto) ? `"${texto.replace(/"/g, '""')}"` : texto;
}

const RESPOSTA_CSV: Record<string, string> = { '-': 'BRANCO', '*': 'RASURA', '?': '' };

const nomeDoArquivo = (p: Pedido, extensao: 'csv' | 'xlsx') => {
  const turma = turmasVisiveis(p).find((t) => t.id === p.params.get('turmaId'));
  return `resultados-s${simuladoDoPedido(p).codigo}${turma ? `-t${turma.codigo}` : ''}.${extensao}`;
};

/** O mock não monta a planilha: só o nome e o tipo imitam o backend. */
const xlsx = (p: Pedido) =>
  new ArquivoResposta(
    'planilha do mock',
    'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
    nomeDoArquivo(p, 'xlsx'),
  );

function csv(p: Pedido): ArquivoResposta {
  const prova = provaDe(p);
  const itens = filtrados(p).sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'));
  const cabecalho = [
    ...'matricula;nome;unidade;turma;situacao;motivo;nota;acertos;erros;brancos;rasuras;anuladas'.split(
      ';',
    ),
    ...prova.map((q) => `q${String(q.numero).padStart(2, '0')}`),
  ];
  const linhas = itens.map((a) => {
    const c = a.correcao;
    const respostas = p.estado.cartoes.find((x) => x.cartaoId === a.cartaoId)?.respostas ?? '';
    return [
      a.matricula,
      a.nome,
      a.unidadeNome,
      a.turmaNome,
      c.situacao,
      c.motivo ?? null,
      c.nota === null ? null : c.nota.toFixed(2).replace('.', ','),
      c.acertos,
      c.erros,
      c.brancos,
      c.rasuras,
      c.anuladas,
      ...prova.map((_, i) =>
        c.situacao === 'Corrigido' ? (RESPOSTA_CSV[respostas[i]] ?? respostas[i]) : '',
      ),
    ];
  });
  const conteudo = [cabecalho, ...linhas].map((l) => l.map(celula).join(';')).join('\r\n');
  // BOM: o Excel reconhece o UTF-8.
  return new ArquivoResposta(
    `\uFEFF${conteudo}\r\n`,
    'text/csv; charset=utf-8',
    nomeDoArquivo(p, 'csv'),
  );
}

export const resultadosMock: ModuloMock<EstadoResultados> = {
  nome: 'resultados',
  semear,
  rotas: [
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/resultados\.csv$/,
      perfil: 'Leitor',
      acao: csv,
    },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/resultados\.xlsx$/,
      perfil: 'Leitor',
      acao: xlsx,
    },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/resultados$/,
      perfil: 'Leitor',
      acao: (p) =>
        paginar(filtrados(p).map(linha).sort(porNomeDoAluno), p.params, {
          texto: (a) => [a.nome, a.matricula],
          ordenacao: {
            nome: por('nome'),
            matricula: por('matricula'),
            nota: porValor<ResultadoAluno>(p.params, (a) => a.nota),
          },
          padrao: 'nome',
        }),
    },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/resultados\/([^/]+)$/,
      perfil: 'Leitor',
      acao: (p): ResultadoDetalhe => {
        const a = participantes(p).find((x) => x.alunoId === p.ids[1]);
        if (!a) throw naoEncontrado();
        return {
          ...a.correcao,
          aluno: { id: a.alunoId, nome: a.nome, matricula: a.matricula },
          turmaNome: a.turmaNome,
          unidadeNome: a.unidadeNome,
          motivo: a.correcao.motivo ?? null,
          cartaoId: a.cartaoId,
          flags: a.flags,
          calculadoEm: a.cartaoId ? (p.estado.calculadoEm[p.ids[0]] ?? null) : null,
        };
      },
    },
    { metodo: 'GET', padrao: /^\/simulados\/([^/]+)\/resumo$/, perfil: 'Leitor', acao: resumo },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/resumo\/turmas$/,
      perfil: 'Leitor',
      acao: (p) =>
        paginarGrupos(
          agrupar(filtrados(p), 'turmaId').map((itens): ResumoTurma => ({
            ...agregado(itens[0].turmaNome, itens),
            turmaId: itens[0].turmaId,
            unidadeNome: itens[0].unidadeNome,
          })),
          p.params,
        ),
    },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/resumo\/unidades$/,
      perfil: 'Leitor',
      acao: (p) =>
        paginarGrupos(
          agrupar(filtrados(p), 'unidadeId').map((itens): ResumoUnidade => ({
            ...agregado(itens[0].unidadeNome, itens),
            unidadeId: itens[0].unidadeId,
          })),
          p.params,
        ),
    },
    {
      metodo: 'POST',
      padrao: /^\/simulados\/([^/]+)\/recalcular$/,
      perfil: 'AdminCliente',
      status: 202,
      acao: (p) => {
        const simulado = simuladoDoPedido(p);
        if (p.ator.unidadeId) {
          throw new MockErro(403, 'acesso-negado', 'Você não tem permissão para esta ação.');
        }
        if (simulado.situacao === 'Rascunho') {
          throw estadoInvalido('O simulado está em rascunho: não há o que recalcular.');
        }
        const job =
          recalculando(p, simulado.id) ??
          criarJob(p, {
            tipo: 'CorrigirSimulado',
            referencia: { tipo: 'Simulado', id: simulado.id },
            total: participantes(p).length,
          });
        return { jobId: job.id };
      },
    },
  ],
  aoTerminarJob: {
    CorrigirSimulado: (job, p) => {
      if (job.estado === 'Concluido' && job.referencia) {
        p.estado.calculadoEm[job.referencia.id] = agora();
      }
    },
  },
};
