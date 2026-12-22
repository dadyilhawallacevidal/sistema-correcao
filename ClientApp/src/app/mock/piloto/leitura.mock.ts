/*
 * Contrato 3.4, itens 50 a 67. A leitura de cada cartão é calculada do cenário
 * (`duvidas`) e das decisões; as imagens são desenhadas a cada pedido. Cartões
 * de um job avançam conforme o `processados` dele.
 */
import {
  CartaoRevisao,
  MarcaRevisao,
  QuestaoRevisao,
} from '@features/leitura/leitura.geometria';
import {
  FLAGS,
  LETRAS,
  QUESTOES,
  desalinhar,
  desenharCartao,
  png,
  recortar,
  regiaoBolha,
  regiaoQuestao,
} from '@features/leitura/mock/cartao-png';
import {
  ArquivoLote,
  ContadoresLote,
  EstadoCartao,
  EstadoLote,
  MotivoAlerta,
  RespostaEfetiva,
  SituacaoAlerta,
  TipoAlerta,
} from '@features/leitura/models/leitura.model';
import { Job } from '@shared/models/job.model';
import { id } from '../mock-dados';
import { MockErro, invalido, naoEncontrado } from '../mock-erro';
import {
  ArquivoResposta,
  CorpoMultipart,
  ModuloMock,
  PedidoPiloto,
  RotaPiloto,
  agora,
  estadoInvalido,
  novoId,
  paginar,
  por,
} from './apoio-mock';
import { avaliacoesMock } from './avaliacoes.mock';
import { IDS_PILOTO, TENANT_PILOTO } from './base';
import { AlunoMock, alunosVisiveis, cadastrosMock, turmasVisiveis } from './cadastros.mock';
import { criarJob, jobsMock } from './jobs.mock';

type Duvida = 'Duvidosa' | 'Rasura' | 'Multipla';
type Decisao = { resposta: 'Letra' | 'Branco' | 'Multipla'; letra: string | null };

interface AlertaPrevisto {
  tipo: TipoAlerta;
  motivo: MotivoAlerta;
  matriculaLida?: string;
  cartaoValidoId?: string;
}

export interface CartaoMock {
  id: string;
  numero: number;
  clienteId: string;
  loteId: string;
  pagina: number;
  estado: EstadoCartao;
  /** Estado ao fim da leitura em andamento. */
  destino: EstadoCartao;
  versao: number;
  simuladoId: string | null;
  alunoId: string | null;
  qrLido: boolean;
  /** Só a identificação manual confere duplicidade (a massa tem poucos alunos). */
  identificacaoManual?: boolean;
  /** `false` = sem leitura (QR ilegível sem prova, página corrompida). */
  temLeitura: boolean;
  duvidas: Record<string, Duvida>;
  /** `null` = pendente. */
  flags: Record<string, boolean | null>;
  decisoes: Record<string, Decisao>;
  alerta: AlertaPrevisto | null;
}

export interface LoteMock {
  id: string;
  codigo: string;
  clienteId: string;
  simuladoId: string | null;
  enviadoPor: string;
  criadoEm: string;
  jobId: string;
  arquivos: ArquivoLote[];
  /** Cartões do job em andamento. */
  emLeitura: string[];
}

export interface AlertaLeituraMock extends AlertaPrevisto {
  id: string;
  cartaoId: string;
  situacao: SituacaoAlerta;
  criadoEm: string;
}

export interface EstadoLeitura {
  lotes: LoteMock[];
  cartoes: CartaoMock[];
  alertas: AlertaLeituraMock[];
}

type Pedido = PedidoPiloto<EstadoLeitura>;

const VALIDOS: EstadoCartao[] = ['Lido', 'Revisado', 'RequerRevisao'];
const flagsVazias = () =>
  Object.fromEntries(FLAGS.map((f) => [f, false])) as Record<string, boolean | null>;

/* ---------- leitura calculada ---------- */

/** Resposta "do aluno" sem dúvida; a cada 19 questões, uma em branco. */
function letraBase(c: CartaoMock, numero: number): string | null {
  return (numero + c.numero) % 19 === 0 ? null : LETRAS[(numero * 7 + c.numero) % LETRAS.length];
}

function marcasDe(c: CartaoMock, numero: number): MarcaRevisao[] {
  const duvida = c.duvidas[numero];
  return LETRAS.map((letra, i) => {
    let preenchimento = 0.03 + ((numero + i) % 5) / 100;
    let duvidosa = false;
    let rasura = false;
    if (duvida === 'Duvidosa') {
      if (letra === 'B') [preenchimento, duvidosa] = [0.58, true];
    } else if (duvida) {
      if (letra === 'B') preenchimento = 0.97;
      if (letra === 'C') {
        preenchimento = duvida === 'Rasura' ? 0.8 : 0.9;
        rasura = duvida === 'Rasura';
      }
    } else if (letra === letraBase(c, numero)) {
      preenchimento = 0.9 + ((numero + c.numero) % 9) / 100;
    }
    return {
      letra,
      preenchimento,
      marcada: preenchimento >= 0.65 && !rasura,
      duvidosa,
      rasura,
      foraDaBolha: false,
      regiao: regiaoBolha(numero, letra),
    };
  });
}

function questaoDe(c: CartaoMock, numero: number): QuestaoRevisao {
  const marcas = marcasDe(c, numero);
  const lidas = marcas.filter((m) => (m.marcada || m.duvidosa) && !m.rasura);
  const sugestao: Decisao =
    lidas.length === 0
      ? { resposta: 'Branco', letra: null }
      : lidas.length === 1
        ? { resposta: 'Letra', letra: lidas[0].letra }
        : { resposta: 'Multipla', letra: null };
  const classificacao =
    c.duvidas[numero] === 'Duvidosa'
      ? 'Duvidosa'
      : sugestao.resposta === 'Letra'
        ? 'Unica'
        : sugestao.resposta;
  const decisao = c.decisoes[numero];
  const efetiva: { resposta: RespostaEfetiva; letra: string | null } =
    decisao ?? (classificacao === 'Duvidosa' ? { resposta: 'Pendente', letra: null } : sugestao);
  return {
    numero,
    classificacao,
    pendente: efetiva.resposta === 'Pendente',
    ...efetiva,
    sugestao,
    marcas,
    regiao: regiaoQuestao(numero),
  };
}

const numeros = Array.from({ length: QUESTOES }, (_, i) => i + 1);
const questoesDe = (c: CartaoMock) =>
  c.temLeitura && c.estado !== 'Recebido' && c.estado !== 'Processando'
    ? numeros.map((n) => questaoDe(c, n))
    : [];
const questoesPendentes = (c: CartaoMock) =>
  questoesDe(c)
    .filter((q) => q.pendente)
    .map((q) => q.numero);
const flagsPendentes = (c: CartaoMock) => FLAGS.filter((f) => c.flags[f] === null);
const temPendencia = (c: CartaoMock) =>
  questoesPendentes(c).length > 0 || flagsPendentes(c).length > 0;

function telaDe(c: CartaoMock) {
  return desenharCartao({
    numero: c.numero,
    temQr: c.qrLido,
    bolha: (questao, letra) => marcasDe(c, questao).find((m) => m.letra === letra)!,
    flag: (nome) => (c.flags[nome] === null ? 0.52 : c.flags[nome] ? 0.95 : 0.05),
  });
}

/* ---------- visibilidade ---------- */

const alunoDe = (p: Pedido, alunoId: string | null): AlunoMock | undefined =>
  p.estadoDe(cadastrosMock).alunos.find((a) => a.id === alunoId);

/** Com escopo de unidade, só cartões de aluno identificado dela. */
function cartoesVisiveis(p: Pedido): CartaoMock[] {
  const doTenant = p.estado.cartoes.filter((c) => c.clienteId === p.ator.clienteId);
  if (!p.ator.unidadeId) return doTenant;
  const meus = new Set(alunosVisiveis(p).map((a) => a.id));
  return doTenant.filter((c) => c.alunoId && meus.has(c.alunoId));
}

function cartaoDoAtor(p: Pedido): CartaoMock {
  sincronizarTudo(p);
  const cartao = cartoesVisiveis(p).find((c) => c.id === p.ids[0]);
  if (!cartao) throw naoEncontrado();
  return cartao;
}

const turmaDe = (p: Pedido, c: CartaoMock) =>
  turmasVisiveis(p).find((t) => t.id === alunoDe(p, c.alunoId)?.turmaId);

/** Filtros comuns de cartões, revisão e alertas. */
function filtrar(p: Pedido, cartoes: CartaoMock[]): CartaoMock[] {
  const q = (nome: string) => p.params.get(nome);
  return cartoes
    .filter((c) => !q('loteId') || c.loteId === q('loteId'))
    .filter((c) => !q('simuladoId') || c.simuladoId === q('simuladoId'))
    .filter((c) => !q('turmaId') || turmaDe(p, c)?.id === q('turmaId'))
    .filter((c) => !q('unidadeId') || turmaDe(p, c)?.unidadeId === q('unidadeId'));
}

const simuladoDe = (p: Pedido, simuladoId: string | null) =>
  p
    .estadoDe(avaliacoesMock)
    .simulados.find((s) => s.id === simuladoId && s.clienteId === p.ator.clienteId);

/* ---------- andamento ---------- */

const alertaAberto = (p: Pedido, cartaoId: string) =>
  p.estado.alertas.find((a) => a.cartaoId === cartaoId && a.situacao === 'Aberto');

function abrirAlerta(p: Pedido, c: CartaoMock, previsto: AlertaPrevisto): void {
  if (alertaAberto(p, c.id)) return;
  p.estado.alertas.push({
    ...previsto,
    id: novoId(),
    cartaoId: c.id,
    situacao: 'Aberto',
    criadoEm: agora(),
  });
}

function resolverAlerta(p: Pedido, c: CartaoMock, situacao: SituacaoAlerta): void {
  const alerta = alertaAberto(p, c.id);
  if (alerta) alerta.situacao = situacao;
  c.alerta = null;
}

/** Fim da leitura de um cartão: estado, alerta e duplicidade. */
function finalizar(p: Pedido, c: CartaoMock): void {
  if (c.estado !== 'Recebido' && c.estado !== 'Processando') return;
  const valido = p.estado.cartoes.find(
    (o) =>
      o.id !== c.id &&
      o.clienteId === c.clienteId &&
      o.simuladoId === c.simuladoId &&
      o.alunoId === c.alunoId &&
      VALIDOS.includes(o.estado),
  );
  c.estado = c.destino;
  if (c.identificacaoManual && !c.alerta && VALIDOS.includes(c.estado) && valido) {
    c.estado = 'Duplicado';
    c.alerta = { tipo: 'Duplicado', motivo: 'cartaoJaRecebido', cartaoValidoId: valido.id };
  }
  if (c.alerta) abrirAlerta(p, c, c.alerta);
}

const jobDe = (p: Pedido, lote: LoteMock) =>
  p.estadoDe(jobsMock).jobs.find((j) => j.id === lote.jobId);
const terminou = (job: Pick<Job, 'estado'> | undefined) =>
  !job || job.estado === 'Concluido' || job.estado === 'Falhou';

function sincronizar(p: Pedido, lote: LoteMock): void {
  const job = jobDe(p, lote);
  const fim = terminou(job);
  const prontos = fim
    ? lote.emLeitura.length
    : Math.floor((job!.processados / job!.total) * lote.emLeitura.length);
  lote.emLeitura.forEach((cartaoId, i) => {
    const c = p.estado.cartoes.find((x) => x.id === cartaoId)!;
    if (i < prontos) finalizar(p, c);
    else if (i === prontos && job!.estado === 'Processando' && c.estado === 'Recebido') {
      c.estado = 'Processando';
    }
  });
  // Cartão reprocessado sozinho não pode ser concluído por um job antigo do lote.
  if (fim) lote.emLeitura = [];
}

const sincronizarTudo = (p: Pedido) => p.estado.lotes.forEach((l) => sincronizar(p, l));

/** Como no backend, o que está na fila sem simulado também conta: pode ser deste. */
export function leituraEmAndamento(p: PedidoPiloto<unknown>, simuladoId: string): boolean {
  const pedido = { ...p, estado: p.estadoDe(leituraMock) } as Pedido;
  sincronizarTudo(pedido);
  const doSimulado = (x: { clienteId: string; simuladoId: string | null }) =>
    x.clienteId === p.ator.clienteId && (x.simuladoId === simuladoId || x.simuladoId === null);
  return (
    pedido.estado.lotes.some((l) => doSimulado(l) && !terminou(jobDe(pedido, l))) ||
    pedido.estado.cartoes.some(
      (c) => doSimulado(c) && (c.estado === 'Recebido' || c.estado === 'Processando'),
    )
  );
}

function contadores(cartoes: CartaoMock[]): ContadoresLote {
  const n = (estado: EstadoCartao) => cartoes.filter((c) => c.estado === estado).length;
  return {
    recebido: n('Recebido'),
    processando: n('Processando'),
    lido: n('Lido'),
    requerRevisao: n('RequerRevisao'),
    revisado: n('Revisado'),
    naoIdentificado: n('NaoIdentificado'),
    duplicado: n('Duplicado'),
    erro: n('Erro'),
    descartado: n('Descartado'),
  };
}

function estadoLote(p: Pedido, lote: LoteMock, c: ContadoresLote): EstadoLote {
  const job = jobDe(p, lote);
  if (!terminou(job)) {
    if (job!.estado === 'NaFila') return 'Recebido';
    return job!.processados === 0 ? 'Dividindo' : 'Lendo';
  }
  if (job?.estado === 'Falhou') return 'Falhou';
  if (c.recebido + c.processando) return 'Lendo';
  return c.requerRevisao + c.naoIdentificado + c.duplicado + c.erro
    ? 'ConcluidoComPendencias'
    : 'Concluido';
}

function resumoLote(p: Pedido, lote: LoteMock) {
  sincronizar(p, lote);
  const cartoes = p.estado.cartoes.filter((c) => c.loteId === lote.id);
  const contagem = contadores(cartoes);
  return {
    id: lote.id,
    codigo: lote.codigo,
    estado: estadoLote(p, lote, contagem),
    totalPaginas: cartoes.length,
    contadores: contagem,
  };
}

function lotesVisiveis(p: Pedido): LoteMock[] {
  const comCartao = new Set(cartoesVisiveis(p).map((c) => c.loteId));
  return p.estado.lotes.filter(
    (l) => l.clienteId === p.ator.clienteId && (!p.ator.unidadeId || comCartao.has(l.id)),
  );
}

function loteDoAtor(p: Pedido): LoteMock {
  const lote = lotesVisiveis(p).find((l) => l.id === p.ids[0]);
  if (!lote) throw naoEncontrado();
  return lote;
}

/* ---------- apoio das ações ---------- */

function conferirVersao(p: Pedido, c: CartaoMock): void {
  if (p.corpo?.versao !== c.versao) {
    throw new MockErro(409, 'conflito', 'O cartão foi alterado por outra pessoa.');
  }
}

function conferirMotivo(motivo: unknown): void {
  const tamanho = typeof motivo === 'string' ? motivo.trim().length : 0;
  if (tamanho < 3 || tamanho > 500) throw invalido({ motivo: ['Informe de 3 a 500 caracteres.'] });
}

function exigirEstado(c: CartaoMock, estados: EstadoCartao[]): void {
  if (!estados.includes(c.estado)) {
    throw estadoInvalido('A ação não é permitida no estado atual do cartão.');
  }
}

const corrigir = (p: Pedido, c: CartaoMock) =>
  criarJob(p, {
    tipo: 'CorrigirSimulado',
    total: 1,
    referencia: { tipo: 'Cartao', id: c.id },
  }).id;

const ler = (p: Pedido, c: CartaoMock) =>
  criarJob(p, { tipo: 'LerCartao', total: 1, referencia: { tipo: 'Cartao', id: c.id } }).id;

/* ---------- visões ---------- */

function linhaCartao(p: Pedido, c: CartaoMock) {
  const aluno = alunoDe(p, c.alunoId);
  return {
    id: c.id,
    numero: c.numero,
    estado: c.estado,
    loteCodigo: p.estado.lotes.find((l) => l.id === c.loteId)!.codigo,
    pagina: c.pagina,
    alunoNome: aluno?.nome ?? null,
    matricula: aluno?.matricula ?? null,
    turmaNome: aluno?.turmaNome ?? null,
    questoesPendentes: questoesPendentes(c),
    flagsPendentes: flagsPendentes(c),
  };
}

function linhaAlerta(p: Pedido, a: AlertaLeituraMock) {
  const c = p.estado.cartoes.find((x) => x.id === a.cartaoId)!;
  return {
    id: a.id,
    tipo: a.tipo,
    motivo: a.motivo,
    situacao: a.situacao,
    cartaoId: c.id,
    cartaoNumero: c.numero,
    matriculaLida: a.matriculaLida ?? null,
    unidadeNome: alunoDe(p, c.alunoId)?.unidadeNome ?? null,
    cartaoVersao: c.versao,
    cartaoValidoId: a.cartaoValidoId ?? null,
    criadoEm: a.criadoEm,
  };
}

function detalheCartao(p: Pedido, c: CartaoMock): CartaoRevisao {
  const aluno = alunoDe(p, c.alunoId);
  const simulado = simuladoDe(p, c.simuladoId);
  const alerta = alertaAberto(p, c.id);
  const questoes = questoesDe(c);
  return {
    id: c.id,
    numero: c.numero,
    versao: c.versao,
    estado: c.estado,
    simulado: simulado ? { id: simulado.id, nome: simulado.nome } : null,
    aluno: aluno ? { id: aluno.id, nome: aluno.nome, matricula: aluno.matricula } : null,
    qrLido: c.qrLido,
    leitura: questoes.length
      ? {
          confianca: Object.keys(c.duvidas).length ? 0.91 : 0.98,
          confiancaAlinhamento: 0.97,
          versaoLayout: 1,
          versaoCalibracao: 0,
          versaoMotor: '0.2.0',
          avisos: [],
        }
      : null,
    questoes,
    flags: questoes.length
      ? FLAGS.map((nome) => ({
          nome,
          marcada: c.flags[nome],
          pendente: c.flags[nome] === null,
          preenchimento: c.flags[nome] === null ? 0.52 : c.flags[nome] ? 0.95 : 0.05,
        }))
      : [],
    alerta: alerta ? linhaAlerta(p, alerta) : null,
  };
}

const imagem = (conteudo: Uint8Array<ArrayBuffer>) => new ArquivoResposta(conteudo, 'image/png');

/* ---------- rotas ---------- */

const rota = (
  metodo: RotaPiloto<EstadoLeitura>['metodo'],
  padrao: RegExp,
  acao: (p: Pedido) => unknown,
  status?: number,
): RotaPiloto<EstadoLeitura> => ({ metodo, padrao, perfil: 'Operador', acao, status });

/** Páginas que cada PDF enviado vira: uma de cada situação. */
const PAGINAS_POR_ARQUIVO: Partial<CartaoMock>[] = [
  {
    destino: 'RequerRevisao',
    alunoId: IDS_PILOTO.alunoAna,
    duvidas: { 17: 'Duvidosa', 21: 'Rasura' },
  },
  { destino: 'Lido', alunoId: IDS_PILOTO.alunoBruno },
  {
    destino: 'NaoIdentificado',
    qrLido: false,
    temLeitura: false,
    alerta: { tipo: 'QrIlegivel', motivo: 'naoDecodificado' },
  },
  {
    destino: 'Duplicado',
    alunoId: IDS_PILOTO.alunoCarla,
    alerta: { tipo: 'Duplicado', motivo: 'cartaoJaRecebido', cartaoValidoId: id(6003) },
  },
];

function novoCartao(dados: Partial<CartaoMock> & Pick<CartaoMock, 'numero' | 'loteId' | 'pagina'>) {
  const destino = dados.destino ?? 'Lido';
  return {
    id: novoId(),
    clienteId: TENANT_PILOTO,
    estado: destino,
    destino,
    versao: 1,
    simuladoId: IDS_PILOTO.simulado7,
    alunoId: null,
    qrLido: true,
    temLeitura: true,
    duvidas: {},
    flags: flagsVazias(),
    decisoes: {},
    alerta: null,
    ...dados,
  } as CartaoMock;
}

function enviarLote(p: Pedido) {
  const { arquivos, campos } = p.corpo as CorpoMultipart;
  const simuladoId = campos['simuladoId'] || null;
  if (simuladoId && simuladoDe(p, simuladoId)?.situacao !== 'EmAplicacao') {
    throw estadoInvalido('O simulado não está em aplicação.');
  }
  if (!arquivos.length) throw invalido({ arquivos: ['Envie ao menos um PDF.'] });
  const conferidos: ArquivoLote[] = arquivos.map((a) => {
    if (!a.nome.toLowerCase().endsWith('.pdf') || !a.tamanho) {
      return { nome: a.nome, aceito: false, motivo: 'O arquivo não é um PDF.' };
    }
    return { nome: a.nome, aceito: true, paginas: PAGINAS_POR_ARQUIVO.length };
  });
  const aceitos = conferidos.filter((a) => a.aceito).length;
  if (!aceitos) {
    throw invalido({ arquivos: [conferidos.map((a) => `${a.nome}: ${a.motivo}`).join(' ')] });
  }

  const loteId = novoId();
  const criadoEm = agora();
  const dia = criadoEm.slice(0, 10).replaceAll('-', '');
  const sequencia = p.estado.lotes.filter((l) => l.codigo.includes(dia)).length + 1;
  let numero = Math.max(920, ...p.estado.cartoes.map((c) => c.numero));
  const cartoes = Array.from({ length: aceitos * PAGINAS_POR_ARQUIVO.length }, (_, i) => ({
    ...novoCartao({
      ...structuredClone(PAGINAS_POR_ARQUIVO[i % PAGINAS_POR_ARQUIVO.length]),
      numero: ++numero,
      loteId,
      pagina: i + 1,
    }),
    clienteId: p.ator.clienteId,
    estado: 'Recebido' as const,
  }));
  p.estado.cartoes.push(...cartoes);
  const job = criarJob(p, {
    tipo: 'ProcessarLote',
    total: cartoes.length,
    referencia: { tipo: 'Lote', id: loteId },
  });
  const lote: LoteMock = {
    id: loteId,
    codigo: `L-${dia}-${String(sequencia).padStart(3, '0')}`,
    clienteId: p.ator.clienteId,
    simuladoId,
    enviadoPor: p.ator.nome,
    criadoEm,
    jobId: job.id,
    arquivos: conferidos,
    emLeitura: cartoes.map((c) => c.id),
  };
  p.estado.lotes.push(lote);
  return { id: lote.id, codigo: lote.codigo, jobId: job.id, arquivos: conferidos };
}

export const leituraMock: ModuloMock<EstadoLeitura> = {
  nome: 'leitura',
  semear: () => {
    const loteId = IDS_PILOTO.lote1;
    const cartao = (n: number, dados: Partial<CartaoMock>) =>
      novoCartao({ id: id(6000 + n), numero: 919 + n, loteId, pagina: n, ...dados });
    const cartoes = [
      cartao(1, { alunoId: IDS_PILOTO.alunoBruno }),
      cartao(2, {
        destino: 'RequerRevisao',
        alunoId: IDS_PILOTO.alunoAna,
        duvidas: { 17: 'Duvidosa', 21: 'Rasura', 30: 'Multipla' },
      }),
      cartao(3, {
        destino: 'RequerRevisao',
        alunoId: IDS_PILOTO.alunoCarla,
        duvidas: { 3: 'Duvidosa', 8: 'Duvidosa' },
        flags: { ...flagsVazias(), ausente: null },
      }),
      cartao(4, {
        destino: 'NaoIdentificado',
        simuladoId: null,
        qrLido: false,
        temLeitura: false,
        alerta: { tipo: 'QrIlegivel', motivo: 'naoDecodificado' },
      }),
      cartao(5, {
        destino: 'NaoIdentificado',
        alerta: {
          tipo: 'AlunoDesconhecido',
          motivo: 'matriculaInexistente',
          matriculaLida: '2019009999',
        },
      }),
      cartao(6, {
        destino: 'Duplicado',
        alunoId: IDS_PILOTO.alunoAna,
        alerta: { tipo: 'Duplicado', motivo: 'cartaoJaRecebido', cartaoValidoId: id(6002) },
      }),
      cartao(7, { destino: 'Erro', alunoId: IDS_PILOTO.alunoCarla, temLeitura: false }),
      cartao(8, {
        destino: 'NaoIdentificado',
        alerta: { tipo: 'TemplateIncompativel', motivo: 'diferenteDaProva' },
      }),
    ];
    return {
      lotes: [
        {
          id: loteId,
          codigo: 'L-20270315-001',
          clienteId: TENANT_PILOTO,
          simuladoId: IDS_PILOTO.simulado7,
          enviadoPor: 'Marina Costa',
          criadoEm: '2027-03-15T11:00:00Z',
          jobId: IDS_PILOTO.jobConcluido,
          arquivos: [{ nome: 'turma-b.pdf', aceito: true, paginas: cartoes.length }],
          emLeitura: [],
        },
      ],
      cartoes,
      alertas: cartoes.flatMap((c, i) =>
        c.alerta
          ? [
              {
                ...c.alerta,
                id: id(7000 + i),
                cartaoId: c.id,
                situacao: 'Aberto' as const,
                criadoEm: '2027-03-15T11:02:00Z',
              },
            ]
          : [],
      ),
    };
  },
  aoTerminarJob: {
    ProcessarLote: (job, p) => {
      const lote = p.estado.lotes.find((l) => l.id === job.referencia?.id);
      if (lote) sincronizar(p, lote);
    },
    LerCartao: (job, p) => {
      const cartao = p.estado.cartoes.find((c) => c.id === job.referencia?.id);
      if (cartao) finalizar(p, cartao);
    },
  },
  rotas: [
    rota('POST', /^\/lotes$/, enviarLote, 202),
    rota('GET', /^\/lotes$/, (p) => {
      const q = (nome: string) => p.params.get(nome);
      const itens = lotesVisiveis(p)
        .filter((l) => !q('simuladoId') || l.simuladoId === q('simuladoId'))
        .filter((l) => !q('de') || l.criadoEm.slice(0, 10) >= q('de')!)
        .filter((l) => !q('ate') || l.criadoEm.slice(0, 10) <= q('ate')!)
        .map((l) => ({
          ...resumoLote(p, l),
          simuladoNome: simuladoDe(p, l.simuladoId)?.nome ?? null,
          enviadoPor: l.enviadoPor,
          criadoEm: l.criadoEm,
        }))
        .filter((l) => !q('estado') || l.estado === q('estado'));
      return paginar(itens, p.params, {
        ordenacao: { criadoEm: por('criadoEm') },
        padrao: '-criadoEm',
      });
    }),
    rota('GET', /^\/lotes\/([^/]+)$/, (p) => {
      const lote = loteDoAtor(p);
      return {
        ...resumoLote(p, lote),
        jobId: lote.jobId,
        arquivos: lote.arquivos,
        simuladoNome: simuladoDe(p, lote.simuladoId)?.nome ?? null,
        enviadoPor: lote.enviadoPor,
        criadoEm: lote.criadoEm,
      };
    }),
    rota(
      'POST',
      /^\/lotes\/([^/]+)\/reprocessar$/,
      (p) => {
        const lote = loteDoAtor(p);
        conferirMotivo(p.corpo?.motivo);
        sincronizar(p, lote);
        if (
          !terminou(jobDe(p, lote)) ||
          simuladoDe(p, lote.simuladoId)?.situacao === 'Encerrado'
        ) {
          throw estadoInvalido('O lote está em leitura ou o simulado foi encerrado.');
        }
        const apenas = (p.corpo?.apenas ?? []) as EstadoCartao[];
        const alvos = p.estado.cartoes.filter(
          (c) => c.loteId === lote.id && apenas.includes(c.estado),
        );
        if (!alvos.length) throw estadoInvalido('Não há cartões nos estados escolhidos.');
        for (const c of alvos) {
          c.destino = c.estado === 'Erro' ? 'Lido' : c.estado;
          c.temLeitura ||= c.estado === 'Erro';
          c.estado = 'Recebido';
          c.versao++;
        }
        lote.emLeitura = alvos.map((c) => c.id);
        lote.jobId = criarJob(p, {
          tipo: 'ProcessarLote',
          total: alvos.length,
          referencia: { tipo: 'Lote', id: lote.id },
        }).id;
        return { jobId: lote.jobId, cartoes: alvos.length };
      },
      202,
    ),
    rota('GET', /^\/cartoes$/, (p) => {
      sincronizarTudo(p);
      const estado = p.params.get('estado');
      const itens = filtrar(p, cartoesVisiveis(p))
        .filter((c) => !estado || c.estado === estado)
        .sort((a, b) => a.numero - b.numero)
        .map((c) => linhaCartao(p, c));
      return paginar(itens, p.params, { texto: (c) => [c.matricula, c.alunoNome, c.numero] });
    }),
    rota('GET', /^\/cartoes\/([^/]+)$/, (p) => detalheCartao(p, cartaoDoAtor(p))),
    rota('GET', /^\/cartoes\/([^/]+)\/imagem$/, (p) => {
      const c = cartaoDoAtor(p);
      const alinhada = (p.params.get('tipo') ?? 'alinhada') === 'alinhada';
      if (alinhada && !c.temLeitura) throw naoEncontrado();
      return imagem(png(alinhada ? telaDe(c) : desalinhar(telaDe(c))));
    }),
    rota('GET', /^\/cartoes\/([^/]+)\/questoes\/(\d+)\/recorte$/, (p) => {
      const c = cartaoDoAtor(p);
      const numero = Number(p.ids[1]);
      if (!c.temLeitura) throw estadoInvalido('O cartão não tem leitura.');
      if (numero < 1 || numero > QUESTOES) throw naoEncontrado();
      return imagem(png(recortar(telaDe(c), regiaoQuestao(numero))));
    }),
    rota('GET', /^\/revisao\/proximo$/, (p) => {
      sincronizarTudo(p);
      const fila = filtrar(p, cartoesVisiveis(p))
        .filter((c) => c.estado === 'RequerRevisao')
        .sort((a, b) => a.numero - b.numero);
      const depoisDe = Number(p.params.get('depoisDe') ?? 0);
      const achado = fila.find((c) => c.numero > depoisDe);
      return achado
        ? { cartaoId: achado.id, numero: achado.numero, restantes: fila.length }
        : undefined;
    }),
    rota('PUT', /^\/cartoes\/([^/]+)\/questoes\/(\d+)\/decisao$/, (p) => {
      const c = cartaoDoAtor(p);
      conferirVersao(p, c);
      exigirEstado(c, VALIDOS);
      const numero = Number(p.ids[1]);
      if (!c.temLeitura || numero < 1 || numero > QUESTOES) throw naoEncontrado();
      const { acao, letra } = p.corpo;
      if (acao === 'Corrigir' && !LETRAS.includes(letra)) {
        throw invalido({ letra: ['Letra fora das alternativas da prova.'] });
      }
      const decisoes: Record<string, Decisao> = {
        Aceitar: questaoDe(c, numero).sugestao,
        Branco: { resposta: 'Branco', letra: null },
        Multipla: { resposta: 'Multipla', letra: null },
        Corrigir: { resposta: 'Letra', letra },
      };
      if (!decisoes[acao]) throw invalido({ acao: ['Ação inválida.'] });
      c.decisoes[numero] = decisoes[acao];
      c.versao++;
      return {
        numero,
        ...decisoes[acao],
        origem: 'Revisao',
        versao: c.versao,
        questoesPendentes: questoesPendentes(c),
        jobId: c.estado === 'RequerRevisao' ? null : corrigir(p, c),
      };
    }),
    rota('PUT', /^\/cartoes\/([^/]+)\/flags$/, (p) => {
      const c = cartaoDoAtor(p);
      conferirVersao(p, c);
      exigirEstado(c, VALIDOS);
      const flags = (p.corpo?.flags ?? {}) as Record<string, boolean>;
      if (Object.keys(flags).some((f) => !FLAGS.includes(f))) {
        throw invalido({ flags: ['Flag desconhecida.'] });
      }
      Object.assign(c.flags, flags);
      c.versao++;
      return {
        flags: FLAGS.map((nome) => ({ nome, marcada: c.flags[nome] })),
        versao: c.versao,
        jobId: c.estado === 'RequerRevisao' ? null : corrigir(p, c),
      };
    }),
    rota(
      'POST',
      /^\/cartoes\/([^/]+)\/confirmar$/,
      (p) => {
        const c = cartaoDoAtor(p);
        conferirVersao(p, c);
        exigirEstado(c, ['RequerRevisao']);
        if (temPendencia(c)) {
          throw new MockErro(409, 'pendencias', 'Há questões ou campos do quadro sem decisão.');
        }
        c.estado = c.destino = 'Revisado';
        c.versao++;
        return { estado: c.estado, versao: c.versao, jobId: corrigir(p, c) };
      },
      202,
    ),
    rota(
      'POST',
      /^\/cartoes\/([^/]+)\/identificar$/,
      (p) => {
        const c = cartaoDoAtor(p);
        conferirVersao(p, c);
        exigirEstado(c, ['NaoIdentificado', ...VALIDOS]);
        const motivo = alertaAberto(p, c.id)?.motivo;
        if (motivo === 'diferenteDaProva' || motivo === 'tipoNaoSuportado') {
          throw estadoInvalido('Este cartão só pode ser descartado.');
        }
        const { simuladoId, alunoId } = p.corpo;
        if (simuladoDe(p, simuladoId)?.situacao !== 'EmAplicacao') {
          throw invalido({ simuladoId: ['Escolha um simulado em aplicação.'] });
        }
        if (!alunosVisiveis(p).some((a) => a.id === alunoId)) {
          throw invalido({ alunoId: ['Aluno não encontrado.'] });
        }
        resolverAlerta(p, c, 'Resolvido');
        Object.assign(c, { simuladoId, alunoId, temLeitura: true, estado: 'Recebido' });
        c.identificacaoManual = true;
        c.destino = temPendencia({ ...c, estado: 'RequerRevisao' }) ? 'RequerRevisao' : 'Lido';
        c.versao++;
        return { estado: c.estado, versao: c.versao, jobId: ler(p, c) };
      },
      202,
    ),
    rota('POST', /^\/cartoes\/([^/]+)\/descartar$/, (p) => {
      const c = cartaoDoAtor(p);
      conferirVersao(p, c);
      conferirMotivo(p.corpo?.motivo);
      if (c.estado === 'Processando' || c.estado === 'Descartado') {
        throw estadoInvalido('O cartão não pode ser descartado agora.');
      }
      resolverAlerta(p, c, 'Descartado');
      c.estado = c.destino = 'Descartado';
      c.versao++;
      return { estado: c.estado, versao: c.versao };
    }),
    rota(
      'POST',
      /^\/cartoes\/([^/]+)\/tornar-valido$/,
      (p) => {
        const c = cartaoDoAtor(p);
        conferirVersao(p, c);
        exigirEstado(c, ['Duplicado']);
        const validoId = alertaAberto(p, c.id)?.cartaoValidoId;
        const anterior = p.estado.cartoes.find((x) => x.id === validoId);
        resolverAlerta(p, c, 'Resolvido');
        c.estado = c.destino = temPendencia({ ...c, estado: 'RequerRevisao' })
          ? 'RequerRevisao'
          : 'Lido';
        c.versao++;
        if (anterior) {
          anterior.estado = anterior.destino = 'Duplicado';
          anterior.versao++;
          anterior.alerta = {
            tipo: 'Duplicado',
            motivo: 'cartaoJaRecebido',
            cartaoValidoId: c.id,
          };
          abrirAlerta(p, anterior, anterior.alerta);
        }
        return {
          estado: c.estado,
          versao: c.versao,
          substituido: anterior?.id ?? '',
          jobId: corrigir(p, c),
        };
      },
      202,
    ),
    rota(
      'POST',
      /^\/cartoes\/([^/]+)\/reprocessar$/,
      (p) => {
        const c = cartaoDoAtor(p);
        conferirMotivo(p.corpo?.motivo);
        exigirEstado(c, [...VALIDOS, 'Erro', 'NaoIdentificado', 'Duplicado']);
        c.destino = c.estado === 'Erro' ? 'Lido' : c.estado;
        c.temLeitura ||= c.estado === 'Erro';
        c.estado = 'Recebido';
        c.versao++;
        return { estado: c.estado, jobId: ler(p, c) };
      },
      202,
    ),
    rota('GET', /^\/alertas\/resumo$/, (p) => {
      sincronizarTudo(p);
      const cartoes = filtrar(p, cartoesVisiveis(p));
      const meus = new Set(cartoes.map((c) => c.id));
      const abertos = p.estado.alertas.filter((a) => a.situacao === 'Aberto' && meus.has(a.cartaoId));
      const tipo = (t: TipoAlerta) => abertos.filter((a) => a.tipo === t).length;
      return {
        revisao: cartoes.filter((c) => c.estado === 'RequerRevisao').length,
        qrIlegivel: tipo('QrIlegivel'),
        alunoDesconhecido: tipo('AlunoDesconhecido'),
        duplicado: tipo('Duplicado'),
        templateIncompativel: tipo('TemplateIncompativel'),
        erro: cartoes.filter((c) => c.estado === 'Erro').length,
      };
    }),
    rota('GET', /^\/alertas$/, (p) => {
      sincronizarTudo(p);
      const meus = new Set(filtrar(p, cartoesVisiveis(p)).map((c) => c.id));
      const situacao = p.params.get('situacao') ?? 'Aberto';
      const tipo = p.params.get('tipo');
      const itens = p.estado.alertas
        .filter((a) => meus.has(a.cartaoId) && a.situacao === situacao)
        .filter((a) => !tipo || a.tipo === tipo)
        .map((a) => linhaAlerta(p, a))
        .sort((a, b) => a.cartaoNumero - b.cartaoNumero);
      return paginar(itens, p.params);
    }),
  ],
};
