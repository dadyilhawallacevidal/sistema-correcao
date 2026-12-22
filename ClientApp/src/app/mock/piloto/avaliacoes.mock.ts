/*
 * Módulo Avaliações (contrato 1.3, 2.1 e 3.3, itens 36 a 49). Outros módulos
 * podem ler `simulados` (inclusive `prova`, o gabarito) com `p.estadoDe(avaliacoesMock)`.
 */
import {
  Documento,
  HistoricoQuestao,
  LETRAS_GABARITO,
  Letra,
  Prova,
  ProvaPayload,
  ProvaQuestao,
  QuestaoPatch,
  SimuladoDetalhe,
  SimuladoPayload,
  SituacaoSimulado,
  TipoDocumento,
  TurmaDoSimulado,
} from '@features/avaliacoes/models/avaliacoes.model';
import { invalido, naoEncontrado, negado, MockErro } from '../mock-erro';
import {
  ArquivoResposta,
  ModuloMock,
  PedidoPiloto,
  agora,
  estadoInvalido,
  novoId,
  paginar,
  por,
} from './apoio-mock';
import { DATA_PILOTO, IDS_PILOTO, TENANT_PILOTO, UNIDADE_PILOTO } from './base';
import { alunosVisiveis, turmasVisiveis } from './cadastros.mock';
import { criarJob } from './jobs.mock';
import { leituraEmAndamento } from './leitura.mock';
import { templatesMock } from './templates.mock';

export type ProvaMock = Omit<Prova, 'pesoTotal'>;

export type SimuladoMock = Omit<SimuladoDetalhe, 'pendenciasRevisao'> & {
  clienteId: string;
  unidadeIds: string[];
  qtdQuestoes: number | null;
  prova: ProvaMock | null;
  historico: HistoricoQuestao[];
  documentos: Documento[];
};

interface Geracao {
  simuladoId: string;
  tipo: TipoDocumento;
  turmas: TurmaDoSimulado[];
}

export interface EstadoAvaliacoes {
  simulados: SimuladoMock[];
  /** Pedidos de documento aguardando o job, por `jobId`. */
  geracoes: Record<string, Geracao>;
}

type Pedido = PedidoPiloto<EstadoAvaliacoes>;

/** Com escopo de unidade, só simulados com turma dela. */
function visiveis(p: Pedido): SimuladoMock[] {
  return p.estado.simulados.filter(
    (s) =>
      s.clienteId === p.ator.clienteId &&
      (!p.ator.unidadeId || s.unidadeIds.includes(p.ator.unidadeId)),
  );
}

function achar(p: Pedido): SimuladoMock {
  const simulado = visiveis(p).find((s) => s.id === p.ids[0]);
  if (!simulado) throw naoEncontrado();
  return simulado;
}

const exigirNaoExcluido = (s: SimuladoMock): SimuladoMock => {
  if (!s.ativo) throw estadoInvalido('O simulado foi excluído.');
  return s;
};

/** Inexistente é 404; restrito a uma unidade é 403; excluído é 409. */
function paraEscrita(p: Pedido): SimuladoMock {
  const simulado = achar(p);
  if (p.ator.unidadeId) throw negado();
  return exigirNaoExcluido(simulado);
}

/** Transferido e Abandono não recebem cartão nem entram na lista. */
function elegiveis(p: Pedido, turmaId: string): number {
  return alunosVisiveis(p).filter(
    (a) =>
      a.turmaId === turmaId && a.ativo && a.situacao !== 'Transferido' && a.situacao !== 'Abandono',
  ).length;
}

/** Turmas do simulado que o ator vê, com a contagem atual de alunos. */
function turmasDo(p: Pedido, s: SimuladoMock): TurmaDoSimulado[] {
  const todas = new Map(turmasVisiveis(p).map((t) => [t.id, t]));
  return s.turmas
    .filter((t) => !p.ator.unidadeId || todas.has(t.id))
    .map((t) => (todas.has(t.id) ? { ...t, alunos: elegiveis(p, t.id) } : t));
}

const gabaritoCompleto = (prova: ProvaMock | null): boolean =>
  !!prova && prova.questoes.length > 0 && prova.questoes.every((q) => q.gabarito);

function detalhe(p: Pedido, s: SimuladoMock): SimuladoDetalhe {
  return {
    id: s.id,
    codigo: s.codigo,
    nome: s.nome,
    anoLetivo: s.anoLetivo,
    periodoInicio: s.periodoInicio,
    periodoFim: s.periodoFim,
    situacao: s.situacao,
    turmas: turmasDo(p, s),
    temProva: !!s.prova,
    gabaritoCompleto: gabaritoCompleto(s.prova),
    pendencias: s.pendencias,
    cartoesLidos: s.cartoesLidos,
    pendenciasRevisao: s.pendencias.revisao,
    ativo: s.ativo,
    criadoEm: s.criadoEm ?? DATA_PILOTO,
    atualizadoEm: s.atualizadoEm ?? DATA_PILOTO,
  };
}

function verProva(prova: ProvaMock): Prova {
  const pesos = prova.questoes.map((q) => q.peso).filter((x): x is number => x !== null);
  return { ...prova, pesoTotal: pesos.length ? pesos.reduce((a, b) => a + b, 0) : null };
}

/** Valida o corpo de `POST`/`PUT /simulados` e devolve as turmas escolhidas. */
function validarSimulado(p: Pedido): {
  dados: SimuladoPayload;
  turmas: TurmaDoSimulado[];
  unidadeIds: string[];
} {
  const c = p.corpo as SimuladoPayload;
  const erros: Record<string, string[]> = {};
  const nome = c.nome?.trim() ?? '';
  if (nome.length < 3 || nome.length > 150) erros['nome'] = ['Informe de 3 a 150 caracteres.'];
  if (!(c.anoLetivo >= 2000 && c.anoLetivo <= 2100)) erros['anoLetivo'] = ['Ano inválido.'];
  if (!c.periodoInicio) erros['periodoInicio'] = ['Campo obrigatório.'];
  if (!c.periodoFim || c.periodoFim < c.periodoInicio) {
    erros['periodoFim'] = ['O fim deve ser igual ou posterior ao início.'];
  }
  const disponiveis = new Map(turmasVisiveis(p).map((t) => [t.id, t]));
  const escolhidas = (c.turmaIds ?? []).map((id) => disponiveis.get(id));
  if (!escolhidas.length || escolhidas.some((t) => !t?.ativo)) {
    erros['turmaIds'] = ['Selecione ao menos uma turma ativa.'];
  }
  if (Object.keys(erros).length) throw invalido(erros);
  return {
    dados: { ...c, nome },
    turmas: escolhidas.map((t) => ({
      id: t!.id,
      nome: `${t!.serie} ${t!.nome}`,
      unidadeNome: t!.unidadeNome,
      alunos: elegiveis(p, t!.id),
    })),
    unidadeIds: [...new Set(escolhidas.map((t) => t!.unidadeId))],
  };
}

function templateDo(p: Pedido, id: string) {
  return p
    .estadoDe(templatesMock)
    .templates.find((t) => t.id === id && t.clienteId === p.ator.clienteId);
}

function validarProva(p: Pedido): ProvaMock {
  const c = p.corpo as ProvaPayload;
  const erros: Record<string, string[]> = {};
  const template = templateDo(p, c.templateId);
  if (!template || template.tipo !== 'Prova' || template.situacao !== 'Ativo') {
    throw invalido({ templateId: ['Escolha um template de prova ativo.'] });
  }
  if (
    c.qtdAlternativas < 2 ||
    c.qtdAlternativas > 5 ||
    c.qtdAlternativas !== template.qtdAlternativas
  ) {
    erros['qtdAlternativas'] = [
      `O template tem ${template.qtdAlternativas} respostas por questão.`,
    ];
  }
  if (c.qtdQuestoes !== template.qtdQuestoes || c.questoes?.length !== c.qtdQuestoes) {
    erros['qtdQuestoes'] = [`O template tem ${template.qtdQuestoes} questões.`];
  }
  const letras = LETRAS_GABARITO.slice(0, c.qtdAlternativas);
  const comPeso = c.questoes.filter((q) => q.peso !== null && q.peso !== undefined).length;
  c.questoes.forEach((q, i) => {
    const erro = (campo: string, texto: string) => (erros[`questoes[${i}].${campo}`] = [texto]);
    if (q.numero !== i + 1) erro('numero', 'Numeração com lacuna.');
    if (q.gabarito && !letras.includes(q.gabarito)) {
      erro('gabarito', `"${q.gabarito}" é inválida: a prova tem ${c.qtdAlternativas} respostas.`);
    }
    if (!q.disciplina?.trim() || q.disciplina.length > 60)
      erro('disciplina', 'Informe de 1 a 60 caracteres.');
    if ((q.assunto?.length ?? 0) > 150) erro('assunto', 'No máximo 150 caracteres.');
    if (q.peso === null || q.peso === undefined) {
      if (comPeso) erro('peso', 'Todas as questões precisam de peso, ou nenhuma.');
    } else if (q.peso < 0 || q.peso > 100) {
      erro('peso', 'O peso vai de 0 a 100.');
    }
  });
  if (Object.keys(erros).length) throw invalido(erros);
  return {
    templateId: template.id,
    templateNome: template.nome,
    qtdAlternativas: c.qtdAlternativas,
    qtdQuestoes: c.qtdQuestoes,
    layoutVersaoId: null,
    questoes: c.questoes.map((q) => ({ ...q, peso: q.peso ?? null, assunto: q.assunto ?? null })),
  };
}

const CAMPOS_HISTORICO = [
  ['gabarito', 'Gabarito'],
  ['peso', 'Peso'],
  ['anulada', 'Anulada'],
  ['disciplina', 'Disciplina'],
  ['assunto', 'Assunto'],
] as const;

const comoTexto = (v: string | number | boolean | null): string | null =>
  v === null ? null : typeof v === 'boolean' ? (v ? 'Sim' : 'Não') : String(v);

function validarPatch(prova: ProvaMock, questao: ProvaQuestao, patch: QuestaoPatch): void {
  const erros: Record<string, string[]> = {};
  const letras = LETRAS_GABARITO.slice(0, prova.qtdAlternativas);
  if (patch.gabarito !== undefined && !letras.includes(patch.gabarito)) {
    erros['gabarito'] = [`A prova tem ${prova.qtdAlternativas} respostas.`];
  }
  if (patch.disciplina !== undefined && !patch.disciplina.trim()) {
    erros['disciplina'] = ['Campo obrigatório.'];
  }
  if (patch.peso !== undefined) {
    const outras = prova.questoes.filter((q) => q.numero !== questao.numero);
    if (outras.length && outras.some((q) => q.peso !== null) !== (patch.peso !== null)) {
      erros['peso'] = ['Todas as questões precisam de peso, ou nenhuma.'];
    } else if (patch.peso !== null && (patch.peso < 0 || patch.peso > 100)) {
      erros['peso'] = ['O peso vai de 0 a 100.'];
    }
  }
  if (Object.keys(erros).length) throw invalido(erros);
}

const TRANSICOES: Record<SituacaoSimulado, SituacaoSimulado[]> = {
  Rascunho: ['EmAplicacao'],
  EmAplicacao: ['Rascunho', 'Encerrado'],
  Encerrado: ['EmAplicacao'],
};

function marcarDesatualizados(s: SimuladoMock): void {
  for (const d of s.documentos) d.desatualizado = true;
}

/** PDF de uma página, com tabela de referências correta (texto só ASCII). */
export function pdfMinimo(texto: string): string {
  const seguro = texto.normalize('NFD').replace(/[^\x20-\x7e]|[()\\]/g, '');
  const conteudo = `BT /F1 14 Tf 50 780 Td (${seguro}) Tj ET`;
  const objetos = [
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>',
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
    `<< /Length ${conteudo.length} >>\nstream\n${conteudo}\nendstream`,
  ];
  let pdf = '%PDF-1.4\n';
  const posicoes = objetos.map((objeto, i) => {
    const posicao = pdf.length;
    pdf += `${i + 1} 0 obj\n${objeto}\nendobj\n`;
    return posicao;
  });
  const xref = pdf.length;
  pdf += `xref\n0 ${objetos.length + 1}\n0000000000 65535 f \n`;
  pdf += posicoes.map((x) => `${String(x).padStart(10, '0')} 00000 n \n`).join('');
  pdf += `trailer\n<< /Size ${objetos.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`;
  return pdf;
}

/** ZIP válido e vazio (só o fim do diretório central). */
function zipVazio(): Uint8Array<ArrayBuffer> {
  const bytes = new Uint8Array(22);
  bytes.set([0x50, 0x4b, 0x05, 0x06]);
  return bytes;
}

function gerarDocumentos(s: SimuladoMock, geracao: Geracao): void {
  for (const turma of geracao.turmas) {
    const anterior = s.documentos.find((d) => d.tipo === geracao.tipo && d.turmaId === turma.id);
    const paginas = geracao.tipo === 'Cartoes' ? turma.alunos : Math.ceil(turma.alunos / 30);
    const documento: Documento = {
      id: anterior?.id ?? novoId(),
      tipo: geracao.tipo,
      turmaId: turma.id,
      turmaNome: turma.nome,
      unidadeNome: turma.unidadeNome,
      paginas,
      tamanhoBytes: paginas * 171_000,
      geradoEm: agora(),
      desatualizado: false,
    };
    if (anterior) Object.assign(anterior, documento);
    else s.documentos.push(documento);
  }
}

function aoGerar(
  job: { id: string; estado: string; referencia?: { id: string } | null },
  p: Pedido,
) {
  const geracao = p.estado.geracoes[job.id];
  if (!geracao || job.estado !== 'Concluido') return;
  const simulado = p.estado.simulados.find((s) => s.id === geracao.simuladoId);
  if (!simulado) return;
  gerarDocumentos(simulado, geracao);
  delete p.estado.geracoes[job.id];
}

/** O status do `PATCH` (200 ou 202) é lido depois de `acao`. */
const rotaPatch: ModuloMock<EstadoAvaliacoes>['rotas'][number] = {
  metodo: 'PATCH',
  padrao: /^\/simulados\/([^/]+)\/prova\/questoes\/(\d+)$/,
  perfil: 'AdminCliente',
  acao: (p) => {
    const s = paraEscrita(p);
    if (s.situacao === 'Encerrado') throw estadoInvalido('Simulado encerrado.');
    const questao = s.prova?.questoes.find((q) => q.numero === Number(p.ids[1]));
    if (!questao) throw naoEncontrado();
    const { motivo: bruto, ...patch } = p.corpo as QuestaoPatch;
    const motivo = bruto?.trim() ?? '';
    if (s.situacao === 'EmAplicacao' && !motivo) {
      throw invalido({ motivo: ['Informe o motivo da alteração.'] });
    }
    if (motivo && (motivo.length < 3 || motivo.length > 500)) {
      throw invalido({ motivo: ['Informe o motivo (3 a 500 caracteres).'] });
    }
    validarPatch(s.prova!, questao, patch);
    let mudou = false;
    for (const [campo, nome] of CAMPOS_HISTORICO) {
      const novo = patch[campo];
      if (novo === undefined || novo === questao[campo]) continue;
      mudou = true;
      // Sem motivo (rascunho) não há histórico.
      if (!motivo) continue;
      s.historico.unshift({
        numero: questao.numero,
        campo: nome,
        valorAnterior: comoTexto(questao[campo]),
        valorNovo: comoTexto(novo),
        motivo,
        usuarioNome: p.ator.nome,
        em: agora(),
      });
    }
    Object.assign(questao, patch);
    const recalcula = mudou && s.situacao === 'EmAplicacao' && s.cartoesLidos > 0;
    if (mudou) s.atualizadoEm = agora();
    rotaPatch.status = recalcula ? 202 : 200;
    const jobId = recalcula
      ? criarJob(p, {
          tipo: 'CorrigirSimulado',
          referencia: { tipo: 'Simulado', id: s.id },
          total: s.cartoesLidos,
        }).id
      : null;
    return { questao: { ...questao }, jobId };
  },
};

/** Gabarito fictício do simulado semeado: A-D em ciclo, LP até a 22 e MA depois. */
function provaSemeada(): ProvaMock {
  return {
    templateId: IDS_PILOTO.template44,
    templateNome: 'Objetiva 44',
    qtdAlternativas: 4,
    qtdQuestoes: 44,
    layoutVersaoId: 'layout-34-1',
    questoes: Array.from({ length: 44 }, (_, i) => ({
      numero: i + 1,
      gabarito: LETRAS_GABARITO[i % 4] as Letra,
      disciplina: i < 22 ? 'Língua Portuguesa' : 'Matemática',
      assunto: null,
      peso: null,
      anulada: false,
    })),
  };
}

export const avaliacoesMock: ModuloMock<EstadoAvaliacoes> = {
  nome: 'avaliacoes',
  semear: () => ({
    geracoes: {},
    simulados: [
      {
        clienteId: TENANT_PILOTO,
        unidadeIds: [UNIDADE_PILOTO],
        ativo: true,
        criadoEm: DATA_PILOTO,
        atualizadoEm: DATA_PILOTO,
        id: IDS_PILOTO.simulado7,
        codigo: 7,
        nome: 'Diagnóstica 1º bim.',
        anoLetivo: 2027,
        periodoInicio: '2027-03-09',
        periodoFim: '2027-03-13',
        situacao: 'EmAplicacao',
        turmas: [
          { id: IDS_PILOTO.turmaB, nome: '5º ano B', unidadeNome: 'E.M. Monte Alegre', alunos: 2 },
        ],
        temProva: true,
        gabaritoCompleto: true,
        pendencias: { revisao: 0, alertas: 0, erros: 0 },
        qtdQuestoes: 44,
        cartoesLidos: 0,
        prova: provaSemeada(),
        historico: [],
        documentos: [],
      },
    ],
  }),
  aoTerminarJob: { GerarCartoes: aoGerar, GerarListaPresenca: aoGerar },
  rotas: [
    {
      metodo: 'GET',
      padrao: /^\/simulados$/,
      perfil: 'Leitor',
      acao: (p) =>
        paginar(
          visiveis(p)
            .filter((s) => String(s.ativo) === (p.params.get('ativo') ?? 'true'))
            .filter((s) =>
              (['anoLetivo', 'situacao'] as const).every(
                (f) => !p.params.get(f) || p.params.get(f) === String(s[f]),
              ),
            )
            .map((s) => {
              const turmas = turmasDo(p, s);
              return {
                id: s.id,
                codigo: s.codigo,
                nome: s.nome,
                anoLetivo: s.anoLetivo,
                periodoInicio: s.periodoInicio,
                periodoFim: s.periodoFim,
                situacao: s.situacao,
                ativo: s.ativo,
                qtdQuestoes: s.qtdQuestoes,
                cartoesLidos: s.cartoesLidos,
                quantidadeTurmas: turmas.length,
                participantes: turmas.reduce((soma, t) => soma + t.alunos, 0),
              };
            }),
          p.params,
          {
            texto: (s) => [s.nome, s.codigo],
            ordenacao: {
              nome: por('nome'),
              periodoInicio: por('periodoInicio'),
              criadoEm: por('codigo'),
            },
            padrao: '-periodoInicio',
          },
        ),
    },
    {
      metodo: 'POST',
      padrao: /^\/simulados$/,
      perfil: 'AdminCliente',
      status: 201,
      acao: (p) => {
        if (p.ator.unidadeId) throw negado();
        const { dados, turmas, unidadeIds } = validarSimulado(p);
        const codigos = p.estado.simulados
          .filter((s) => s.clienteId === p.ator.clienteId)
          .map((s) => s.codigo);
        const simulado: SimuladoMock = {
          clienteId: p.ator.clienteId,
          unidadeIds,
          ativo: true,
          criadoEm: agora(),
          atualizadoEm: agora(),
          id: novoId(),
          codigo: Math.max(0, ...codigos) + 1,
          nome: dados.nome,
          anoLetivo: dados.anoLetivo,
          periodoInicio: dados.periodoInicio,
          periodoFim: dados.periodoFim,
          situacao: 'Rascunho',
          turmas,
          temProva: false,
          gabaritoCompleto: false,
          pendencias: { revisao: 0, alertas: 0, erros: 0 },
          qtdQuestoes: null,
          cartoesLidos: 0,
          prova: null,
          historico: [],
          documentos: [],
        };
        p.estado.simulados.push(simulado);
        return { id: simulado.id, codigo: simulado.codigo, situacao: 'Rascunho', temProva: false };
      },
    },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)$/,
      perfil: 'Leitor',
      acao: (p) => detalhe(p, achar(p)),
    },
    {
      metodo: 'PUT',
      padrao: /^\/simulados\/([^/]+)$/,
      perfil: 'AdminCliente',
      acao: (p) => {
        const s = paraEscrita(p);
        if (s.situacao === 'Encerrado') throw estadoInvalido('Simulado encerrado.');
        const { dados, turmas, unidadeIds } = validarSimulado(p);
        const ids = (lista: TurmaDoSimulado[]) =>
          lista
            .map((t) => t.id)
            .sort()
            .join();
        const mudaTurmas = ids(turmas) !== ids(s.turmas);
        if (s.situacao !== 'Rascunho' && (mudaTurmas || dados.anoLetivo !== s.anoLetivo)) {
          throw estadoInvalido('Turmas e ano letivo só mudam enquanto o simulado é rascunho.');
        }
        if (mudaTurmas) {
          s.turmas = turmas;
          s.unidadeIds = unidadeIds;
          marcarDesatualizados(s);
        }
        Object.assign(s, {
          nome: dados.nome,
          anoLetivo: dados.anoLetivo,
          periodoInicio: dados.periodoInicio,
          periodoFim: dados.periodoFim,
          atualizadoEm: agora(),
        });
        return detalhe(p, s);
      },
    },
    {
      metodo: 'DELETE',
      padrao: /^\/simulados\/([^/]+)$/,
      perfil: 'AdminCliente',
      acao: (p) => {
        const s = achar(p);
        if (p.ator.unidadeId) throw negado();
        // Repetir a exclusão não é erro.
        if (!s.ativo) return;
        if (s.situacao !== 'Rascunho') throw estadoInvalido('Só rascunhos podem ser excluídos.');
        s.ativo = false;
        s.atualizadoEm = agora();
      },
    },
    {
      metodo: 'POST',
      padrao: /^\/simulados\/([^/]+)\/transicoes$/,
      perfil: 'AdminCliente',
      acao: (p) => {
        const s = paraEscrita(p);
        const { para, confirmarPendencias } = p.corpo as {
          para: SituacaoSimulado;
          confirmarPendencias?: boolean;
        };
        if (!TRANSICOES[s.situacao].includes(para)) {
          throw estadoInvalido('Transição não permitida no estado atual.');
        }
        if (s.situacao === 'Rascunho') {
          if (!gabaritoCompleto(s.prova))
            throw estadoInvalido('Complete o gabarito antes de iniciar.');
          if (templateDo(p, s.prova!.templateId)?.situacao !== 'Ativo') {
            throw estadoInvalido('O template da prova não está ativo.');
          }
          if (s.turmas.some((t) => !elegiveis(p, t.id))) {
            throw estadoInvalido('Há turma sem aluno elegível.');
          }
        }
        // Bloqueio: `confirmarPendencias` não passa por cima.
        if (s.situacao === 'EmAplicacao' && leituraEmAndamento(p, s.id)) {
          throw new MockErro(
            409,
            'pendencias',
            'Há cartões em leitura. Aguarde o processamento terminar.',
          );
        }
        if (para === 'Rascunho') {
          if (s.cartoesLidos > 0) throw estadoInvalido('Já há cartões lidos.');
          marcarDesatualizados(s);
        }
        const { revisao, alertas, erros } = s.pendencias;
        if (para === 'Encerrado' && revisao + alertas + erros > 0 && !confirmarPendencias) {
          throw new MockErro(
            409,
            'pendencias',
            `Há ${revisao} cartões em revisão, ${alertas} alertas abertos e ${erros} com erro.`,
          );
        }
        s.situacao = para;
        return { id: s.id, situacao: s.situacao };
      },
    },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/prova$/,
      perfil: 'Operador',
      acao: (p) => {
        const s = achar(p);
        if (!s.prova) throw naoEncontrado();
        return verProva(s.prova);
      },
    },
    {
      metodo: 'PUT',
      padrao: /^\/simulados\/([^/]+)\/prova$/,
      perfil: 'Operador',
      acao: (p) => {
        const s = paraEscrita(p);
        if (s.situacao !== 'Rascunho') throw estadoInvalido('A prova só muda em rascunho.');
        const prova = validarProva(p);
        if (s.prova && s.prova.templateId !== prova.templateId) marcarDesatualizados(s);
        else prova.layoutVersaoId = s.prova?.layoutVersaoId ?? null;
        s.prova = prova;
        s.qtdQuestoes = prova.qtdQuestoes;
        s.temProva = true;
        s.gabaritoCompleto = gabaritoCompleto(prova);
        return verProva(prova);
      },
    },
    rotaPatch,
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/prova\/historico$/,
      perfil: 'AdminCliente',
      acao: (p) => paginar(achar(p).historico, p.params),
    },
    {
      metodo: 'POST',
      padrao: /^\/simulados\/([^/]+)\/documentos$/,
      perfil: 'Operador',
      status: 202,
      acao: (p) => {
        const s = exigirNaoExcluido(achar(p));
        if (s.situacao === 'Encerrado') throw estadoInvalido('Simulado encerrado.');
        const { tipo, turmaIds } = p.corpo as { tipo: TipoDocumento; turmaIds: string[] };
        if (!s.prova) {
          throw invalido({ prova: ['Defina a prova antes de gerar os documentos.'] });
        }
        if (tipo === 'Cartoes' && !templateDo(p, s.prova.templateId)?.temMaster) {
          throw invalido({ templateId: ['O template não tem a imagem master.'] });
        }
        const turmas = turmasDo(p, s).filter((t) => !turmaIds.length || turmaIds.includes(t.id));
        if (!turmas.length || turmas.some((t) => !t.alunos)) {
          throw invalido({ turmaIds: ['Há turma sem aluno elegível.'] });
        }
        const job = criarJob(p, {
          tipo: tipo === 'Cartoes' ? 'GerarCartoes' : 'GerarListaPresenca',
          referencia: { tipo: 'Simulado', id: s.id },
          total: turmas.reduce((soma, t) => soma + t.alunos, 0),
        });
        p.estado.geracoes[job.id] = { simuladoId: s.id, tipo, turmas };
        return { jobId: job.id };
      },
    },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/documentos$/,
      perfil: 'Operador',
      acao: (p) => {
        const s = achar(p);
        const turmas = new Set(turmasDo(p, s).map((t) => t.id));
        return s.documentos.filter((d) => turmas.has(d.turmaId));
      },
    },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)\/documentos\/zip$/,
      perfil: 'Operador',
      acao: (p) => {
        const s = achar(p);
        const tipo = p.params.get('tipo');
        const turmas = new Set(turmasDo(p, s).map((t) => t.id));
        if (!s.documentos.some((d) => turmas.has(d.turmaId) && (!tipo || d.tipo === tipo))) {
          throw naoEncontrado();
        }
        const sufixo =
          tipo === 'ListaPresenca' ? 'presenca' : tipo === 'Cartoes' ? 'cartoes' : 'documentos';
        return new ArquivoResposta(
          zipVazio(),
          'application/zip',
          `simulado-${s.codigo}-${sufixo}.zip`,
        );
      },
    },
    {
      metodo: 'GET',
      padrao: /^\/documentos\/([^/]+)\/conteudo$/,
      perfil: 'Operador',
      acao: (p) => {
        for (const s of visiveis(p)) {
          const d = s.documentos.find((x) => x.id === p.ids[0]);
          if (!d) continue;
          const turma = turmasVisiveis(p).find((t) => t.id === d.turmaId);
          if (p.ator.unidadeId && !turma) break;
          const prefixo = d.tipo === 'Cartoes' ? 'cartoes' : 'presenca';
          return new ArquivoResposta(
            pdfMinimo(`${prefixo} - simulado ${s.codigo} - ${d.turmaNome}`),
            'application/pdf',
            `${prefixo}-s${s.codigo}-t${turma?.codigo ?? 0}.pdf`,
          );
        }
        throw naoEncontrado();
      },
    },
  ],
};
