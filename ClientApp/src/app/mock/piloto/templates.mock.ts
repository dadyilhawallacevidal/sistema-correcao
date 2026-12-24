/*
 * Templates de cartão (contrato 3.2, itens 18 a 35). Extração, prévia e master são
 * fictícios: as bolhas saem de uma grade calculada e o PNG é gerado aqui, sem canvas.
 * Quem escreve é AdminCliente ou acima, sem escopo de unidade (contrato 8.2, item 5).
 * O desenho de layout fica em `desenhos.mock.ts`.
 *
 * Atalhos para demonstrar erros da extração:
 * - `minimoAlternativas` acima das alternativas do cadastro: a extração falha;
 * - `minimoLinhasPorColuna` acima das linhas por coluna: layout inconsistente.
 */
import {
  CalibracaoValores,
  CampoPosicao,
  ConjuntoCargaInicial,
  LayoutDetalhe,
  Posicao,
  Regiao,
  TemplateDetalhe,
  TemplatePayload,
  TipoTemplate,
  VERSOES_TXT,
} from '@features/templates/models/templates.model';
import {
  AvisoDeLayout,
  DocumentoDesenho,
  PerfilDoDesenho,
} from '@features/templates/models/desenho.model';
import { duplicado, invalido, MockErro, naoEncontrado, negado } from '../mock-erro';
import { IDS } from '../mock-dados';
import {
  agora,
  ArquivoEnviadoMock,
  ArquivoResposta,
  CorpoMultipart,
  estadoInvalido,
  ModuloMock,
  novoId,
  paginar,
  PedidoPiloto,
  por,
  RotaPiloto,
} from './apoio-mock';
import { desenharDesenho } from './desenho-png.mock';
import { perfilDaVersao, perfilEfetivo } from './perfil.mock';
import { Tela } from './png.mock';
import { DATA_PILOTO, IDS_PILOTO, TENANT_PILOTO } from './base';
import { criarJob } from './jobs.mock';

export type TemplateMock = TemplateDetalhe & {
  clienteId: string;
  /** Sem `dataUrl`, o `GET .../master` gera a imagem. */
  master?: {
    largura: number;
    altura: number;
    dataUrl?: string;
    /** Master desenhado: foto do documento publicado. */
    desenho?: FotoDoDesenho;
  } | null;
  calibracao?: CalibracaoValores;
};

export interface FotoDoDesenho {
  documento: DocumentoDesenho;
  perfil: PerfilDoDesenho;
}

export type LayoutMock = LayoutDetalhe & {
  templateId: string;
  criadoEm: string;
  jobId: string | null;
  /** Versões de origem `Desenho`. */
  desenho?: FotoDoDesenho;
  /** O master do template mudou depois desta versão (o servidor compara o `MasterHash`). */
  masterTrocado?: boolean;
  /** Carga inicial sem master: a versão nasce sem `MasterHash` e o master enviado depois é conferido pelas bolhas. */
  semHashDoMaster?: boolean;
};

export interface EstadoTemplates {
  templates: TemplateMock[];
  layouts: LayoutMock[];
}

export const LARGURA_MASTER = 2480;
export const ALTURA_MASTER = 3508;
const QR_PADRAO: Regiao = { x: 100, y: 100, largura: 540, altura: 540 };
const LIMITE_MASTER = 20 * 1024 * 1024;
/** Acima disto o upload não é guardado, para caber no `localStorage`. */
const LIMITE_GUARDADO = 1024 * 1024;

const PADROES = {
  limiarMarcada: 0.65,
  limiarDuvidoso: 0.45,
  razaoRasura: 0.85,
  nivelTintaSolida: 128,
  detectarMarcaForaDaBolha: true,
};

const CALIBRACAO_VAZIA: CalibracaoValores = {
  limiarMarcada: null,
  limiarDuvidoso: null,
  razaoRasura: null,
  nivelTintaSolida: null,
  detectarMarcaForaDaBolha: null,
};

/* ---------- geometria fictícia ---------- */

export interface BolhaMock {
  x: number;
  y: number;
  raio: number;
}

interface GradeMock {
  bolhas: BolhaMock[];
  numeros: { x: number; y: number; numero: number }[];
}

export const linhasPorColuna = (questoes: number) => Math.ceil(questoes / (questoes > 26 ? 2 : 1));

export function gradeDoLayout(questoes: number, alternativas: number): GradeMock {
  const linhas = linhasPorColuna(questoes);
  const passoY = Math.min(100, Math.floor(2200 / linhas));
  const passoX = Math.min(100, Math.floor(880 / alternativas));
  const raio = Math.min(24, Math.floor(passoY / 3));
  const grade: GradeMock = { bolhas: [], numeros: [] };
  for (let q = 0; q < questoes; q++) {
    const x = 260 + Math.floor(q / linhas) * 1150;
    const y = 1100 + (q % linhas) * passoY;
    grade.numeros.push({ x: x - 130, y, numero: q + 1 });
    for (let a = 0; a < alternativas; a++) grade.bolhas.push({ x: x + a * passoX, y, raio });
  }
  /* Quadro do aplicador (4 flags) e código de deficiência (10). */
  for (let f = 0; f < 4; f++) grade.bolhas.push({ x: 300 + f * 140, y: 820, raio: 24 });
  for (let c = 0; c < 10; c++) grade.bolhas.push({ x: 1300 + c * 90, y: 820, raio: 24 });
  return grade;
}

/** Desenha o cartão fictício em 1240 px (metade do master). */
function desenharCartao(
  questoes: number,
  alternativas: number,
  qr: Regiao,
  destacarQr: boolean,
): Uint8Array<ArrayBuffer> {
  const tela = new Tela(LARGURA_MASTER / 2, ALTURA_MASTER / 2);
  for (const [x, y] of [
    [20, 20],
    [tela.largura - 50, 20],
    [20, tela.altura - 50],
    [tela.largura - 50, tela.altura - 50],
  ]) {
    tela.retangulo(x, y, 30, 30, 0);
  }
  const q = { x: qr.x >> 1, y: qr.y >> 1, w: qr.largura >> 1, h: qr.altura >> 1 };
  tela.retangulo(q.x, q.y, q.w, q.h, destacarQr ? 90 : 200);
  tela.retangulo(q.x + 6, q.y + 6, q.w - 12, q.h - 12, destacarQr ? 225 : 240);
  const grade = gradeDoLayout(questoes, alternativas);
  for (const { x, y, raio } of grade.bolhas) tela.anel(x >> 1, y >> 1, raio >> 1, 2, 40);
  for (const { x, y, numero } of grade.numeros) tela.numero(numero, x >> 1, (y >> 1) - 7, 3);
  return tela.png();
}

/** Largura e altura do IHDR; `null` se o conteúdo não é PNG. */
function dimensoesPng(dataUrl: string): { largura: number; altura: number } | null {
  const inicio = dataUrl.slice(dataUrl.indexOf(',') + 1).slice(0, 32);
  const bytes = Uint8Array.from(atob(inicio), (c) => c.charCodeAt(0));
  if (bytes.length < 24 || bytes[1] !== 80 || bytes[2] !== 78 || bytes[3] !== 71) return null;
  const visao = new DataView(bytes.buffer);
  return { largura: visao.getUint32(16), altura: visao.getUint32(20) };
}

const doDataUrl = (dataUrl: string) =>
  Uint8Array.from(atob(dataUrl.slice(dataUrl.indexOf(',') + 1)), (c) => c.charCodeAt(0));

/* ---------- semente e carga inicial ---------- */

interface Modelo {
  codigoQr: number;
  tipo: TipoTemplate;
  nome: string;
  qtdQuestoes: number;
  qtdAlternativas: number;
}

const modelo = (
  codigoQr: number,
  nome: string,
  qtdQuestoes: number,
  tipo: TipoTemplate = 'Prova',
): Modelo => ({ codigoQr, nome, qtdQuestoes, qtdAlternativas: 4, tipo });

const CONJUNTOS: Record<ConjuntoCargaInicial, { modelos: Modelo[]; semMaster: number[] }> = {
  'semed-manaus': {
    modelos: [
      modelo(32, 'Fluência leitora', 10),
      modelo(33, 'Objetiva 26', 26),
      modelo(34, 'Objetiva 44', 44),
      modelo(36, 'Objetiva 44 · 5º ano', 44),
      modelo(37, 'Objetiva 44 · ampliado', 44),
      modelo(38, 'Objetiva 52 · 9º ano', 52),
      modelo(39, 'Discursiva com sub-itens', 12, 'Discursivo'),
    ],
    semMaster: [37, 38, 39],
  },
  'seduc-pa': {
    modelos: [
      modelo(33, 'Objetiva 26', 26),
      modelo(36, 'Objetiva 44', 44),
      modelo(37, 'Objetiva 44 · ampliado', 44),
      modelo(38, 'Objetiva 52', 52),
    ],
    semMaster: [],
  },
  saquarema: {
    modelos: [8, 9, 10, 11].map((c) => modelo(c, `Objetiva ${c}`, 44)),
    semMaster: [],
  },
  boavista: { modelos: [1, 2, 4].map((c) => modelo(c, `Objetiva ${c}`, 44)), semMaster: [] },
  sjm: { modelos: [1, 2, 5].map((c) => modelo(c, `Objetiva ${c}`, 44)), semMaster: [] },
};

const CONJUNTO_DO_CLIENTE: Record<string, ConjuntoCargaInicial> = {
  [IDS.manaus]: 'semed-manaus',
  [IDS.seducpa]: 'seduc-pa',
  [IDS.saquarema]: 'saquarema',
  [IDS.boavista]: 'boavista',
  [IDS.meriti]: 'sjm',
};

/** Cadastro de um template com master enviado por arquivo. */
const SEM_DESENHO = {
  origemMaster: 'Arquivo',
  temDesenho: false,
  qtdFlags: null,
  qtdCodigoDeficiencia: null,
} as const;

export const posicoesPadrao = (qr: Regiao): Posicao[] => [
  { campo: 'Qr', ...qr },
  { campo: 'Nome', x: 700, y: 180, largura: 1600, altura: 70, tamanhoFonte: 11 },
  { campo: 'Matricula', x: 700, y: 270, largura: 700, altura: 60, tamanhoFonte: 11 },
  { campo: 'Turma', x: 700, y: 350, largura: 900, altura: 60, tamanhoFonte: 11 },
  { campo: 'Unidade', x: 700, y: 430, largura: 1600, altura: 60, tamanhoFonte: 11 },
];

export const layoutNovo = (
  template: Pick<TemplateMock, 'id' | 'qtdQuestoes' | 'qtdAlternativas'>,
  dados: Pick<LayoutMock, 'id' | 'versao' | 'situacao' | 'origem' | 'motivo'> & Partial<LayoutMock>,
): LayoutMock => ({
  templateId: template.id,
  jobId: null,
  criadoEm: DATA_PILOTO,
  largura: LARGURA_MASTER,
  altura: ALTURA_MASTER,
  qtdQuestoes: template.qtdQuestoes,
  qtdAlternativas: template.qtdAlternativas,
  qtdFlags: 4,
  qtdCodigoDeficiencia: 10,
  circulosIgnorados: 2,
  consistente: true,
  divergencias: [],
  qr: { ...QR_PADRAO },
  publicadoEm: null,
  avisos: [],
  importado: false,
  posicoes: null,
  ...dados,
});

function semear(): EstadoTemplates {
  const objetiva44: TemplateMock = {
    ...SEM_DESENHO,
    clienteId: TENANT_PILOTO,
    id: IDS_PILOTO.template44,
    tipo: 'Prova',
    codigoQr: 34,
    nome: 'Objetiva 44',
    qtdQuestoes: 44,
    qtdAlternativas: 4,
    versaoTxt: '1.2',
    situacao: 'Ativo',
    temMaster: true,
    master: { largura: LARGURA_MASTER, altura: ALTURA_MASTER },
    emUso: true,
    layoutPublicado: { id: 'layout-34-1', versao: 1 },
    calibracaoVersao: 0,
    posicoes: posicoesPadrao(QR_PADRAO),
    criadoEm: DATA_PILOTO,
    atualizadoEm: DATA_PILOTO,
  };
  return {
    templates: [
      objetiva44,
      {
        ...SEM_DESENHO,
        clienteId: TENANT_PILOTO,
        id: '0193f5a0-0000-7000-a000-000000002002',
        tipo: 'Prova',
        codigoQr: 50,
        nome: 'Objetiva 20 (A–E)',
        qtdQuestoes: 20,
        qtdAlternativas: 5,
        versaoTxt: null,
        situacao: 'Rascunho',
        temMaster: false,
        master: null,
        emUso: false,
        layoutPublicado: null,
        calibracaoVersao: 0,
        posicoes: posicoesPadrao(QR_PADRAO),
        criadoEm: DATA_PILOTO,
        atualizadoEm: DATA_PILOTO,
      },
      {
        ...SEM_DESENHO,
        origemMaster: 'Desenho',
        qtdCodigoDeficiencia: 0,
        clienteId: TENANT_PILOTO,
        id: IDS_PILOTO.templateDesenhado,
        tipo: 'Prova',
        codigoQr: 70,
        nome: 'Cartão desenhado (demonstração)',
        qtdQuestoes: 40,
        qtdAlternativas: 4,
        versaoTxt: null,
        situacao: 'Rascunho',
        temMaster: false,
        master: null,
        emUso: false,
        layoutPublicado: null,
        calibracaoVersao: 0,
        posicoes: posicoesPadrao(QR_PADRAO),
        criadoEm: DATA_PILOTO,
        atualizadoEm: DATA_PILOTO,
      },
    ],
    layouts: [
      layoutNovo(objetiva44, {
        id: 'layout-34-1',
        versao: 1,
        situacao: 'Publicada',
        origem: 'CargaInicial',
        motivo: 'Carga inicial',
        publicadoEm: DATA_PILOTO,
      }),
    ],
  };
}

/** `alinhamento-fraco` sempre impede publicar; os demais, quando marcados como bloqueantes. */
const bloqueantes = (avisos: readonly AvisoDeLayout[] = []) =>
  avisos.filter((a) => a.bloqueante || a.codigo === 'alinhamento-fraco');

/* ---------- apoio das rotas ---------- */

type Pedido = PedidoPiloto<EstadoTemplates>;

export function escrever(p: PedidoPiloto<unknown>): void {
  if (p.ator.unidadeId) throw negado();
}

export function doTenant(p: Pedido, id = p.ids[0]): TemplateMock {
  const achado = p.estado.templates.find((t) => t.id === id && t.clienteId === p.ator.clienteId);
  if (!achado) throw naoEncontrado();
  return achado;
}

export const layoutsDe = (p: Pedido, template: TemplateMock) =>
  p.estado.layouts.filter((l) => l.templateId === template.id).sort((a, b) => b.versao - a.versao);

function layoutDe(p: Pedido, template: TemplateMock): LayoutMock {
  const layout = layoutsDe(p, template).find((l) => l.versao === Number(p.ids[1]));
  if (!layout) throw naoEncontrado();
  return layout;
}

function publicar({
  clienteId: _c,
  master: _m,
  calibracao: _k,
  ...template
}: TemplateMock): TemplateDetalhe {
  // Estado salvo antes destes campos não os tem.
  return {
    ...SEM_DESENHO,
    ...template,
    criadoEm: template.criadoEm ?? DATA_PILOTO,
    atualizadoEm: template.atualizadoEm ?? DATA_PILOTO,
  };
}

const publicarLayout = ({
  templateId: _t,
  criadoEm: _c,
  jobId: _j,
  desenho: _d,
  ...layout
}: LayoutMock): LayoutDetalhe => ({
  ...layout,
  avisos: (layout.avisos ?? []).map((a) => ({ ...a, bloqueante: a.bloqueante ?? false })),
  importado: layout.importado ?? false,
  posicoes: layout.posicoes ?? null,
});

const inteiroEntre = (v: unknown, minimo: number, maximo: number): v is number =>
  typeof v === 'number' && Number.isInteger(v) && v >= minimo && v <= maximo;

function validarTemplate(p: Pedido, corpo: TemplatePayload, id: string | null): TemplatePayload {
  const erros: Record<string, string[]> = {};
  const exigir = (campo: string, ok: boolean, mensagem: string) => {
    if (!ok) erros[campo] = [mensagem];
  };
  const nome = String(corpo.nome ?? '').trim();
  exigir('tipo', ['Prova', 'Qse', 'Discursivo'].includes(corpo.tipo), 'Tipo inválido.');
  exigir('codigoQr', inteiroEntre(corpo.codigoQr, 1, 99999), 'Use um número de 1 a 99999.');
  exigir('nome', nome.length >= 3 && nome.length <= 100, 'Informe de 3 a 100 caracteres.');
  exigir('qtdQuestoes', inteiroEntre(corpo.qtdQuestoes, 1, 200), 'Use um número de 1 a 200.');
  exigir('qtdAlternativas', inteiroEntre(corpo.qtdAlternativas, 2, 10), 'Use um número de 2 a 10.');
  exigir(
    'versaoTxt',
    !corpo.versaoTxt || VERSOES_TXT.includes(corpo.versaoTxt),
    'Versão do .txt desconhecida.',
  );
  const perfil = perfilDaVersao(corpo.versaoTxt ?? null);
  const semValor = (v: unknown) => v === undefined || v === null;
  exigir(
    'qtdFlags',
    semValor(corpo.qtdFlags) || (!!perfil && inteiroEntre(corpo.qtdFlags, 0, 8)),
    perfil ? 'Use um número de 0 a 8.' : 'Esta versão do .txt não aceita a quantidade.',
  );
  exigir(
    'qtdCodigoDeficiencia',
    semValor(corpo.qtdCodigoDeficiencia) ||
      (!!perfil &&
        inteiroEntre(corpo.qtdCodigoDeficiencia, 0, 12) &&
        corpo.qtdCodigoDeficiencia % perfil.porLinha === 0),
    perfil
      ? `Use de 0 a 12, em linhas de ${perfil.porLinha}.`
      : 'Esta versão do .txt não aceita a quantidade.',
  );
  exigir(
    'origemMaster',
    corpo.origemMaster === undefined ||
      corpo.origemMaster === 'Arquivo' ||
      (corpo.origemMaster === 'Desenho' && corpo.tipo === 'Prova' && !!perfil),
    'O desenho vale para templates de prova com .txt de 1.0 a 1.4.',
  );
  if (Object.keys(erros).length) throw invalido(erros);
  if (
    p.estado.templates.some(
      (t) => t.id !== id && t.clienteId === p.ator.clienteId && t.codigoQr === corpo.codigoQr,
    )
  ) {
    throw duplicado('código do QR');
  }
  return {
    tipo: corpo.tipo,
    codigoQr: corpo.codigoQr,
    nome,
    qtdQuestoes: corpo.qtdQuestoes,
    qtdAlternativas: corpo.qtdAlternativas,
    versaoTxt: corpo.versaoTxt ?? null,
    origemMaster: corpo.origemMaster,
    qtdFlags: corpo.qtdFlags ?? null,
    qtdCodigoDeficiencia: corpo.qtdCodigoDeficiencia ?? null,
  };
}

/** Regras de `Template.ConfigurarCartao` (data-model.md, `template`). */
function configurarCartao(
  template: TemplateMock,
  payload: TemplatePayload,
  travado: boolean,
): Pick<TemplateMock, 'origemMaster' | 'qtdFlags' | 'qtdCodigoDeficiencia'> {
  const origemMaster = payload.origemMaster ?? template.origemMaster ?? 'Arquivo';
  if (template.emUso && origemMaster !== (template.origemMaster ?? 'Arquivo')) {
    throw estadoInvalido('Template em uso não muda a origem do master.');
  }
  if (
    origemMaster === 'Desenho' &&
    (payload.tipo !== 'Prova' || !perfilDaVersao(payload.versaoTxt ?? null))
  ) {
    throw invalido({
      origemMaster: ['O desenho vale para templates de prova com .txt de 1.0 a 1.4.'],
    });
  }
  const flags = payload.qtdFlags ?? null;
  const codigo = payload.qtdCodigoDeficiencia ?? null;
  if (!travado) {
    return {
      origemMaster,
      qtdFlags: flags,
      qtdCodigoDeficiencia: origemMaster === 'Desenho' ? (codigo ?? 0) : codigo,
    };
  }
  const antes = perfilEfetivo(template.versaoTxt, template.qtdFlags, template.qtdCodigoDeficiencia);
  const depois = perfilEfetivo(
    template.versaoTxt,
    flags ?? template.qtdFlags,
    codigo ?? template.qtdCodigoDeficiencia,
  );
  if (
    antes.flags.length !== depois.flags.length ||
    antes.letrasCodigo.length !== depois.letrasCodigo.length
  ) {
    throw estadoInvalido('Depois de publicado ou em uso, as quantidades não mudam.');
  }
  return {
    origemMaster,
    qtdFlags: template.qtdFlags,
    qtdCodigoDeficiencia: template.qtdCodigoDeficiencia,
  };
}

/** Upload, extração e posições manuais só valem para master enviado por arquivo. */
function exigirArquivo(template: TemplateMock): void {
  if (template.origemMaster === 'Desenho') {
    throw estadoInvalido('O cartão deste template é desenhado no sistema.');
  }
}

function enviarMaster(p: Pedido) {
  escrever(p);
  const template = doTenant(p);
  exigirArquivo(template);
  const arquivo: ArquivoEnviadoMock | undefined = (p.corpo as CorpoMultipart).arquivo;
  if (!arquivo) throw invalido({ arquivo: ['Envie o PNG do master.'] });
  if (template.emUso && template.temMaster) {
    throw estadoInvalido('Template em uso não troca o master.');
  }
  if (arquivo.tamanho > LIMITE_MASTER) {
    throw new MockErro(413, 'arquivo-grande', 'O master passa de 20 MB.');
  }
  const dimensoes = dimensoesPng(arquivo.dataUrl);
  if (!dimensoes) throw new MockErro(415, 'tipo-nao-suportado', 'O arquivo não é um PNG.');
  if (dimensoes.largura < 1000 || dimensoes.largura > 10000) {
    throw invalido({ arquivo: ['A largura deve ficar entre 1000 e 10000 px.'] });
  }
  const publicado = layoutsDe(p, template).find((l) => l.situacao === 'Publicada');
  if (publicado) {
    const esperada = publicado.largura / publicado.altura;
    if (Math.abs(dimensoes.largura / dimensoes.altura - esperada) / esperada > 0.01) {
      throw invalido({ arquivo: ['A proporção não coincide com a do layout publicado.'] });
    }
  }
  const normalizado = {
    largura: LARGURA_MASTER,
    altura: Math.round((dimensoes.altura * LARGURA_MASTER) / dimensoes.largura),
  };
  template.temMaster = true;
  template.master = {
    ...normalizado,
    dataUrl: arquivo.tamanho <= LIMITE_GUARDADO ? arquivo.dataUrl : undefined,
  };
  for (const l of layoutsDe(p, template)) l.masterTrocado = true;
  return { temMaster: true, ...normalizado };
}

function extrair(p: Pedido) {
  escrever(p);
  const template = doTenant(p);
  exigirArquivo(template);
  const corpo = p.corpo ?? {};
  const motivo = String(corpo.motivo ?? '').trim();
  if (motivo.length < 3 || motivo.length > 300) {
    throw invalido({ motivo: ['Informe de 3 a 300 caracteres.'] });
  }
  if (!template.temMaster) throw invalido({ master: ['Envie o master antes de extrair.'] });
  const existentes = layoutsDe(p, template);
  if (existentes.some((l) => l.situacao === 'Extraindo')) {
    throw estadoInvalido('Já há uma extração em andamento.');
  }
  const parametros = corpo.parametros ?? {};
  const versao = (existentes[0]?.versao ?? 0) + 1;
  const qr: Regiao = parametros.qr ?? { ...QR_PADRAO };
  const falha = (parametros.minimoAlternativas ?? 0) > template.qtdAlternativas;
  const perdeu =
    (parametros.minimoLinhasPorColuna ?? 4) > linhasPorColuna(template.qtdQuestoes) ? 1 : 0;
  const job = criarJob(p, {
    tipo: 'ExtrairLayout',
    referencia: { tipo: 'Template', id: template.id },
    total: 3,
    falharCom: falha ? 'Nenhum grupo de bolhas com os parâmetros informados.' : undefined,
  });
  const layout = layoutNovo(template, {
    id: novoId(),
    versao,
    situacao: 'Extraindo',
    origem: 'Extracao',
    motivo,
    jobId: job.id,
    criadoEm: agora(),
    qr,
    qtdQuestoes: template.qtdQuestoes - perdeu,
  });
  p.estado.layouts.push(layout);
  return { jobId: job.id, layoutId: layout.id, versao };
}

function calibracaoDe(template: TemplateMock) {
  const valores = template.calibracao ?? CALIBRACAO_VAZIA;
  return {
    versao: template.calibracaoVersao,
    valores,
    efetivos: {
      limiarMarcada: valores.limiarMarcada ?? PADROES.limiarMarcada,
      limiarDuvidoso: valores.limiarDuvidoso ?? PADROES.limiarDuvidoso,
      razaoRasura: valores.razaoRasura ?? PADROES.razaoRasura,
      nivelTintaSolida: valores.nivelTintaSolida ?? PADROES.nivelTintaSolida,
      detectarMarcaForaDaBolha:
        valores.detectarMarcaForaDaBolha ?? PADROES.detectarMarcaForaDaBolha,
    },
  };
}

function gravarCalibracao(p: Pedido) {
  escrever(p);
  const template = doTenant(p);
  const c: CalibracaoValores = { ...CALIBRACAO_VAZIA, ...p.corpo };
  const erros: Record<string, string[]> = {};
  const faixa = (campo: keyof CalibracaoValores, minimo: number, maximo: number) => {
    const v = c[campo] as number | null;
    if (v !== null && !(v >= minimo && v <= maximo)) {
      erros[campo] = [`Use um valor de ${minimo} a ${maximo}.`];
    }
  };
  faixa('limiarMarcada', 0.3, 0.95);
  faixa('limiarDuvidoso', 0.1, 0.9);
  faixa('razaoRasura', 0.5, 1);
  faixa('nivelTintaSolida', 0, 255);
  if ((c.limiarDuvidoso ?? PADROES.limiarDuvidoso) >= (c.limiarMarcada ?? PADROES.limiarMarcada)) {
    erros['limiarDuvidoso'] ??= ['Deve ser menor que o limiar de marcada.'];
  }
  if (Object.keys(erros).length) throw invalido(erros);
  template.calibracao = c;
  template.calibracaoVersao++;
  template.atualizadoEm = agora();
  return calibracaoDe(template);
}

const sobrepoe = (a: Regiao, b: BolhaMock) =>
  b.x + b.raio > a.x &&
  b.x - b.raio < a.x + a.largura &&
  b.y + b.raio > a.y &&
  b.y - b.raio < a.y + a.altura;

function gravarPosicoes(p: Pedido) {
  escrever(p);
  const template = doTenant(p);
  exigirArquivo(template);
  const enviadas: Posicao[] = p.corpo?.posicoes ?? [];
  const publicado = layoutsDe(p, template).find((l) => l.situacao === 'Publicada');
  const altura = publicado?.altura ?? template.master?.altura ?? ALTURA_MASTER;
  const bolhas = publicado
    ? gradeDoLayout(publicado.qtdQuestoes, publicado.qtdAlternativas).bolhas
    : [];
  const padroes = posicoesPadrao(publicado?.qr ?? QR_PADRAO);
  const erros: Record<string, string[]> = {};
  enviadas.forEach((posicao, i) => {
    const chave = `posicoes[${i}]`;
    const conhecida = padroes.some((x) => x.campo === posicao.campo);
    const fora =
      posicao.x < 0 ||
      posicao.y < 0 ||
      posicao.largura < 1 ||
      posicao.altura < 1 ||
      posicao.x + posicao.largura > LARGURA_MASTER ||
      posicao.y + posicao.altura > altura;
    if (!conhecida) erros[chave] = ['Campo desconhecido.'];
    else if (fora) erros[chave] = ['Fora da página.'];
    else if (bolhas.some((b) => sobrepoe(posicao, b)))
      erros[chave] = ['Sobre uma bolha do layout.'];
    else if (posicao.campo !== 'Qr' && !inteiroEntre(posicao.tamanhoFonte ?? 11, 6, 24)) {
      erros[chave] = ['Fonte de 6 a 24 pt.'];
    }
  });
  if (Object.keys(erros).length) throw invalido(erros);
  const porCampo = new Map<CampoPosicao, Posicao>(enviadas.map((x) => [x.campo, x]));
  template.posicoes = padroes.map((padrao) => porCampo.get(padrao.campo) ?? padrao);
  template.atualizadoEm = agora();
  return { posicoes: template.posicoes };
}

function cargaInicial(p: Pedido) {
  escrever(p);
  const conjunto: ConjuntoCargaInicial | undefined =
    p.corpo?.conjunto ?? CONJUNTO_DO_CLIENTE[p.ator.clienteId];
  if (!conjunto || !Object.hasOwn(CONJUNTOS, conjunto)) {
    throw invalido({ conjunto: ['Conjunto desconhecido.'] });
  }
  const { modelos, semMaster } = CONJUNTOS[conjunto];
  const resposta = { criados: 0, ignorados: 0, semMaster: [] as number[] };
  for (const m of modelos) {
    if (
      p.estado.templates.some((t) => t.clienteId === p.ator.clienteId && t.codigoQr === m.codigoQr)
    ) {
      resposta.ignorados++;
      continue;
    }
    const temMaster = !semMaster.includes(m.codigoQr);
    const layoutId = novoId();
    const template: TemplateMock = {
      ...SEM_DESENHO,
      ...m,
      clienteId: p.ator.clienteId,
      id: novoId(),
      versaoTxt: '1.2',
      situacao: 'Ativo',
      temMaster,
      master: temMaster ? { largura: LARGURA_MASTER, altura: ALTURA_MASTER } : null,
      emUso: false,
      layoutPublicado: { id: layoutId, versao: 1 },
      calibracaoVersao: 0,
      posicoes: posicoesPadrao(QR_PADRAO),
      criadoEm: agora(),
      atualizadoEm: agora(),
    };
    p.estado.templates.push(template);
    p.estado.layouts.push(
      layoutNovo(template, {
        id: layoutId,
        versao: 1,
        situacao: 'Publicada',
        origem: 'CargaInicial',
        motivo: 'Carga inicial',
        publicadoEm: agora(),
        semHashDoMaster: !temMaster,
      }),
    );
    resposta.criados++;
    if (!temMaster) resposta.semMaster.push(m.codigoQr);
  }
  return resposta;
}

const rota = (
  metodo: RotaPiloto<EstadoTemplates>['metodo'],
  padrao: RegExp,
  acao: RotaPiloto<EstadoTemplates>['acao'],
  status?: number,
): RotaPiloto<EstadoTemplates> => ({
  metodo,
  padrao,
  acao,
  status,
  perfil: metodo === 'GET' ? 'Operador' : 'AdminCliente',
});

export const templatesMock: ModuloMock<EstadoTemplates> = {
  nome: 'templates',
  semear,
  aoTerminarJob: {
    ExtrairLayout: (job, p) => {
      const layout = p.estado.layouts.find((l) => l.jobId === job.id);
      const template = p.estado.templates.find((t) => t.id === layout?.templateId);
      if (!layout || !template) return;
      if (job.estado === 'Falhou') {
        layout.situacao = 'Falhou';
        layout.consistente = false;
        layout.divergencias = [job.erro ?? 'Falha na extração.'];
        return;
      }
      layout.situacao = 'Rascunho';
      layout.consistente = layout.qtdQuestoes === template.qtdQuestoes;
      layout.divergencias = layout.consistente
        ? []
        : [`Cadastro tem ${template.qtdQuestoes} questões; o layout tem ${layout.qtdQuestoes}.`];
    },
  },
  rotas: [
    rota('GET', /^\/templates$/, (p) =>
      paginar(
        p.estado.templates
          .filter((t) => t.clienteId === p.ator.clienteId)
          .filter((t) =>
            (['tipo', 'situacao', 'qtdAlternativas', 'qtdQuestoes'] as const).every(
              (f) => !p.params.get(f) || p.params.get(f) === String(t[f]),
            ),
          )
          .map(publicar)
          .map(({ posicoes: _p, emUso: _u, layoutPublicado, calibracaoVersao: _v, ...t }) => ({
            ...t,
            versaoLayoutPublicada: layoutPublicado?.versao ?? null,
          })),
        p.params,
        {
          texto: (t) => [t.nome, t.codigoQr],
          ordenacao: { codigoQr: por('codigoQr'), nome: por('nome') },
          padrao: 'codigoQr',
        },
      ),
    ),
    rota('POST', /^\/templates\/carga-inicial$/, (p) => cargaInicial(p)),
    rota(
      'POST',
      /^\/templates$/,
      (p) => {
        escrever(p);
        const payload = validarTemplate(p, p.corpo, null);
        const template: TemplateMock = {
          ...SEM_DESENHO,
          ...payload,
          ...configurarCartao({ ...SEM_DESENHO } as unknown as TemplateMock, payload, false),
          versaoTxt: payload.versaoTxt ?? null,
          clienteId: p.ator.clienteId,
          id: novoId(),
          situacao: 'Rascunho',
          temMaster: false,
          master: null,
          emUso: false,
          layoutPublicado: null,
          calibracaoVersao: 0,
          posicoes: posicoesPadrao(QR_PADRAO),
          criadoEm: agora(),
          atualizadoEm: agora(),
        };
        p.estado.templates.push(template);
        return publicar(template);
      },
      201,
    ),
    rota('GET', /^\/templates\/([^/]+)$/, (p) => publicar(doTenant(p))),
    rota('PUT', /^\/templates\/([^/]+)$/, (p) => {
      escrever(p);
      const template = doTenant(p);
      const payload = validarTemplate(p, p.corpo, template.id);
      const travado = template.emUso || layoutsDe(p, template).some((l) => l.publicadoEm);
      const mudou = (
        ['tipo', 'codigoQr', 'qtdQuestoes', 'qtdAlternativas', 'versaoTxt'] as const
      ).some((c) => (payload[c] ?? null) !== template[c]);
      if (travado && mudou) {
        throw estadoInvalido('Depois de publicado ou em uso, só o nome pode mudar.');
      }
      const cartao = configurarCartao(template, payload, travado);
      Object.assign(template, payload, cartao, { atualizadoEm: agora() });
      return publicar(template);
    }),
    rota('PUT', /^\/templates\/([^/]+)\/master$/, (p) => enviarMaster(p)),
    rota('GET', /^\/templates\/([^/]+)\/master$/, (p) => {
      const template = doTenant(p);
      if (!template.temMaster) throw naoEncontrado();
      const { dataUrl, desenho } = template.master ?? {};
      const conteudo = dataUrl
        ? doDataUrl(dataUrl)
        : desenho
          ? desenharDesenho(desenho.documento, desenho.perfil)
          : desenharCartao(template.qtdQuestoes, template.qtdAlternativas, QR_PADRAO, false);
      return new ArquivoResposta(conteudo, 'image/png');
    }),
    rota('POST', /^\/templates\/([^/]+)\/layouts$/, (p) => extrair(p), 202),
    rota('GET', /^\/templates\/([^/]+)\/layouts$/, (p) =>
      layoutsDe(p, doTenant(p)).map((l) => ({
        id: l.id,
        versao: l.versao,
        situacao: l.situacao,
        origem: l.origem,
        consistente: l.consistente,
        motivo: l.motivo,
        criadoEm: l.criadoEm ?? DATA_PILOTO,
        bloqueios: [...new Set(bloqueantes(l.avisos).map((a) => a.codigo))],
      })),
    ),
    rota('GET', /^\/templates\/([^/]+)\/layouts\/(\d+)$/, (p) =>
      publicarLayout(layoutDe(p, doTenant(p))),
    ),
    rota('GET', /^\/templates\/([^/]+)\/layouts\/(\d+)\/previa$/, (p) => {
      const layout = layoutDe(p, doTenant(p));
      if (layout.situacao === 'Extraindo' || layout.situacao === 'Falhou') {
        throw estadoInvalido('Este layout não tem pré-visualização.');
      }
      return new ArquivoResposta(
        layout.desenho
          ? desenharDesenho(layout.desenho.documento, layout.desenho.perfil, { destacar: true })
          : desenharCartao(layout.qtdQuestoes, layout.qtdAlternativas, layout.qr, true),
        'image/png',
      );
    }),
    rota('POST', /^\/templates\/([^/]+)\/layouts\/(\d+)\/publicar$/, (p) => {
      escrever(p);
      const template = doTenant(p);
      const layout = layoutDe(p, template);
      if (layout.situacao !== 'Rascunho' || !layout.consistente) {
        throw estadoInvalido('Só um rascunho consistente pode ser publicado.');
      }
      if (layout.desenho) {
        if (template.origemMaster !== 'Desenho') {
          throw estadoInvalido('A origem do master deste template voltou a ser arquivo.');
        }
        if (template.emUso) throw estadoInvalido('Template em uso não troca o master.');
        const impedem = bloqueantes(layout.avisos);
        if (impedem.some((a) => a.codigo === 'alinhamento-fraco')) {
          throw new MockErro(
            409,
            'alinhamento-fraco',
            'O cartão tem pouca estrutura para o alinhamento da leitura.',
          );
        }
        if (impedem.length) {
          throw new MockErro(409, 'conferencia-reprovada', 'A conferência do cartão reprovou.', {
            avisos: impedem.map((a) => a.mensagem),
          });
        }
        template.temMaster = true;
        template.master = {
          largura: layout.largura,
          altura: layout.altura,
          desenho: layout.desenho,
        };
        template.posicoes = layout.posicoes!;
        for (const l of layoutsDe(p, template)) l.masterTrocado = l !== layout;
      }
      for (const anterior of layoutsDe(p, template)) {
        if (anterior.situacao === 'Publicada') anterior.situacao = 'Arquivada';
      }
      layout.situacao = 'Publicada';
      layout.publicadoEm = agora();
      template.layoutPublicado = { id: layout.id, versao: layout.versao };
      template.atualizadoEm = agora();
      const { id, versao, situacao, publicadoEm } = layout;
      return { id, versao, situacao, publicadoEm };
    }),
    rota('POST', /^\/templates\/([^/]+)\/layouts\/(\d+)\/arquivar$/, (p) => {
      escrever(p);
      const template = doTenant(p);
      const layout = layoutDe(p, template);
      if (layout.situacao !== 'Rascunho' && layout.situacao !== 'Publicada') {
        throw estadoInvalido('Esta versão não pode ser arquivada.');
      }
      if (layout.situacao === 'Publicada') {
        if (template.situacao === 'Ativo') {
          throw estadoInvalido('É a única versão publicada de um template ativo.');
        }
        template.layoutPublicado = null;
      }
      layout.situacao = 'Arquivada';
      return { id: layout.id, versao: layout.versao, situacao: layout.situacao };
    }),
    rota('GET', /^\/templates\/([^/]+)\/calibracao$/, (p) => calibracaoDe(doTenant(p))),
    rota('PUT', /^\/templates\/([^/]+)\/calibracao$/, (p) => gravarCalibracao(p)),
    rota('PUT', /^\/templates\/([^/]+)\/posicoes$/, (p) => gravarPosicoes(p)),
    rota('POST', /^\/templates\/([^/]+)\/ativar$/, (p) => {
      escrever(p);
      const template = doTenant(p);
      if (template.situacao === 'Ativo') throw estadoInvalido('O template já está ativo.');
      if (!template.layoutPublicado) {
        throw estadoInvalido('Publique um layout antes de ativar.');
      }
      template.situacao = 'Ativo';
      template.atualizadoEm = agora();
      return { id: template.id, situacao: template.situacao };
    }),
    rota('POST', /^\/templates\/([^/]+)\/arquivar$/, (p) => {
      escrever(p);
      const template = doTenant(p);
      if (template.situacao === 'Arquivado') {
        throw estadoInvalido('O template já está arquivado.');
      }
      template.situacao = 'Arquivado';
      template.atualizadoEm = agora();
      return { id: template.id, situacao: template.situacao };
    }),
  ],
};
