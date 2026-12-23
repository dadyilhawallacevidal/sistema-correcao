/*
 * Templates de cartão (contrato 3.2, itens 18 a 35). Extração, prévia e master são
 * fictícios: as bolhas saem de uma grade calculada e o PNG é gerado aqui, sem canvas.
 * Quem escreve é AdminCliente ou acima, sem escopo de unidade (contrato 8.2, item 5).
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
import { DATA_PILOTO, IDS_PILOTO, TENANT_PILOTO } from './base';
import { criarJob } from './jobs.mock';

export type TemplateMock = TemplateDetalhe & {
  clienteId: string;
  /** Sem `dataUrl`, o `GET .../master` gera a imagem. */
  master?: { largura: number; altura: number; dataUrl?: string } | null;
  calibracao?: CalibracaoValores;
};

export type LayoutMock = LayoutDetalhe & {
  templateId: string;
  criadoEm: string;
  jobId: string | null;
};

export interface EstadoTemplates {
  templates: TemplateMock[];
  layouts: LayoutMock[];
}

const LARGURA_MASTER = 2480;
const ALTURA_MASTER = 3508;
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

const linhasPorColuna = (questoes: number) => Math.ceil(questoes / (questoes > 26 ? 2 : 1));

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

/* ---------- PNG em tons de cinza, com deflate sem compressão ---------- */

const TABELA_CRC = Array.from({ length: 256 }, (_, n) => {
  let c = n;
  for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});

function crc32(bytes: Uint8Array): number {
  let c = 0xffffffff;
  for (let i = 0; i < bytes.length; i++) c = TABELA_CRC[(c ^ bytes[i]) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

function bloco(tipo: string, dados: Uint8Array): Uint8Array {
  const saida = new Uint8Array(dados.length + 12);
  const visao = new DataView(saida.buffer);
  visao.setUint32(0, dados.length);
  for (let i = 0; i < 4; i++) saida[4 + i] = tipo.charCodeAt(i);
  saida.set(dados, 8);
  visao.setUint32(8 + dados.length, crc32(saida.subarray(4, 8 + dados.length)));
  return saida;
}

function zlibSemCompressao(dados: Uint8Array): Uint8Array {
  const partes = Math.ceil(dados.length / 0xffff);
  const saida = new Uint8Array(dados.length + partes * 5 + 6);
  saida.set([0x78, 0x01]);
  let posicao = 2;
  for (let i = 0; i < partes; i++) {
    const parte = dados.subarray(i * 0xffff, (i + 1) * 0xffff);
    const n = parte.length;
    saida.set([i === partes - 1 ? 1 : 0, n & 0xff, n >> 8, ~n & 0xff, (~n >> 8) & 0xff], posicao);
    saida.set(parte, posicao + 5);
    posicao += 5 + n;
  }
  let a = 1;
  let b = 0;
  for (let i = 0; i < dados.length; i++) {
    a = (a + dados[i]) % 65521;
    b = (b + a) % 65521;
  }
  new DataView(saida.buffer).setUint32(posicao, ((b << 16) | a) >>> 0);
  return saida;
}

function png(largura: number, altura: number, pixels: Uint8Array): Uint8Array<ArrayBuffer> {
  const linhas = new Uint8Array((largura + 1) * altura);
  for (let y = 0; y < altura; y++) {
    linhas.set(pixels.subarray(y * largura, (y + 1) * largura), y * (largura + 1) + 1);
  }
  const cabecalho = new Uint8Array(13);
  const visao = new DataView(cabecalho.buffer);
  visao.setUint32(0, largura);
  visao.setUint32(4, altura);
  cabecalho.set([8, 0, 0, 0, 0], 8);
  const partes = [
    new Uint8Array([137, 80, 78, 71, 13, 10, 26, 10]),
    bloco('IHDR', cabecalho),
    bloco('IDAT', zlibSemCompressao(linhas)),
    bloco('IEND', new Uint8Array()),
  ];
  const saida = new Uint8Array(partes.reduce((soma, p) => soma + p.length, 0));
  partes.reduce((posicao, p) => {
    saida.set(p, posicao);
    return posicao + p.length;
  }, 0);
  return saida;
}

/* Algarismos 3x5, um bit por ponto, de cima para baixo. */
const ALGARISMOS = [31599, 11415, 29671, 29647, 23497, 31183, 31215, 29257, 31727, 31695];

/** Desenha o cartão fictício em 1240 px (metade do master). */
function desenharCartao(
  questoes: number,
  alternativas: number,
  qr: Regiao,
  destacarQr: boolean,
): Uint8Array<ArrayBuffer> {
  const largura = LARGURA_MASTER / 2;
  const altura = ALTURA_MASTER / 2;
  const pixels = new Uint8Array(largura * altura).fill(255);
  const retangulo = (x: number, y: number, w: number, h: number, tom: number) => {
    for (let j = Math.max(0, y); j < Math.min(altura, y + h); j++) {
      pixels.fill(tom, j * largura + Math.max(0, x), j * largura + Math.min(largura, x + w));
    }
  };
  for (const [x, y] of [
    [20, 20],
    [largura - 50, 20],
    [20, altura - 50],
    [largura - 50, altura - 50],
  ]) {
    retangulo(x, y, 30, 30, 0);
  }
  const q = {
    x: qr.x >> 1,
    y: qr.y >> 1,
    w: qr.largura >> 1,
    h: qr.altura >> 1,
  };
  retangulo(q.x, q.y, q.w, q.h, destacarQr ? 90 : 200);
  retangulo(q.x + 6, q.y + 6, q.w - 12, q.h - 12, destacarQr ? 225 : 240);
  const grade = gradeDoLayout(questoes, alternativas);
  for (const { x, y, raio } of grade.bolhas) {
    const r = raio >> 1;
    for (let dy = -r; dy <= r; dy++) {
      for (let dx = -r; dx <= r; dx++) {
        const d = Math.hypot(dx, dy);
        if (d <= r && d > r - 2) retangulo((x >> 1) + dx, (y >> 1) + dy, 1, 1, 40);
      }
    }
  }
  for (const { x, y, numero } of grade.numeros) {
    [...String(numero)].forEach((algarismo, i) => {
      for (let bit = 0; bit < 15; bit++) {
        if ((ALGARISMOS[Number(algarismo)] >> (14 - bit)) & 1) {
          retangulo(
            (x >> 1) + i * 12 + (bit % 3) * 3,
            (y >> 1) - 7 + Math.floor(bit / 3) * 3,
            3,
            3,
            0,
          );
        }
      }
    });
  }
  return png(largura, altura, pixels);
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

const posicoesPadrao = (qr: Regiao): Posicao[] => [
  { campo: 'Qr', ...qr },
  { campo: 'Nome', x: 700, y: 180, largura: 1600, altura: 70, tamanhoFonte: 11 },
  { campo: 'Matricula', x: 700, y: 270, largura: 700, altura: 60, tamanhoFonte: 11 },
  { campo: 'Turma', x: 700, y: 350, largura: 900, altura: 60, tamanhoFonte: 11 },
  { campo: 'Unidade', x: 700, y: 430, largura: 1600, altura: 60, tamanhoFonte: 11 },
];

const layoutNovo = (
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

/* ---------- apoio das rotas ---------- */

type Pedido = PedidoPiloto<EstadoTemplates>;

function escrever(p: Pedido): void {
  if (p.ator.unidadeId) throw negado();
}

function doTenant(p: Pedido): TemplateMock {
  const achado = p.estado.templates.find(
    (t) => t.id === p.ids[0] && t.clienteId === p.ator.clienteId,
  );
  if (!achado) throw naoEncontrado();
  return achado;
}

const layoutsDe = (p: Pedido, template: TemplateMock) =>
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
    ...template,
    criadoEm: template.criadoEm ?? DATA_PILOTO,
    atualizadoEm: template.atualizadoEm ?? DATA_PILOTO,
  };
}

const publicarLayout = ({
  templateId: _t,
  criadoEm: _c,
  jobId: _j,
  ...layout
}: LayoutMock): LayoutDetalhe => layout;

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
  };
}

function enviarMaster(p: Pedido) {
  escrever(p);
  const template = doTenant(p);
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
  return { temMaster: true, ...normalizado };
}

function extrair(p: Pedido) {
  escrever(p);
  const template = doTenant(p);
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
      Object.assign(template, payload, { atualizadoEm: agora() });
      return publicar(template);
    }),
    rota('PUT', /^\/templates\/([^/]+)\/master$/, (p) => enviarMaster(p)),
    rota('GET', /^\/templates\/([^/]+)\/master$/, (p) => {
      const template = doTenant(p);
      if (!template.temMaster) throw naoEncontrado();
      const conteudo = template.master?.dataUrl
        ? doDataUrl(template.master.dataUrl)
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
        desenharCartao(layout.qtdQuestoes, layout.qtdAlternativas, layout.qr, true),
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
