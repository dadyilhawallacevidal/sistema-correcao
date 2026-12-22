/* Contrato do piloto: seções 1.4, 2.2, 2.3, 3.4 (itens 50 a 67) e 4.3. */
import {
  EstadoCartao,
  EstadoLote,
  SituacaoAlerta,
  SituacaoSimulado,
} from '@shared/models/estados.model';
import { JobAceito } from '@shared/models/job.model';
import { ParametrosListagem } from '@shared/models/pagina.model';

export type { EstadoCartao, EstadoLote, SituacaoAlerta, SituacaoSimulado };

/* ---------- lotes ---------- */

/** `multipart/form-data`: `arquivos` (PDF), `simuladoId?`, `descricao?`. */
export const LIMITES_LOTE = {
  quantidadeMaxima: 20,
  tamanhoMaximo: 100 * 1024 * 1024,
  tamanhoTotalMaximo: 200 * 1024 * 1024,
  paginasMaximas: 2000,
};

export interface ArquivoLote {
  nome: string;
  aceito: boolean;
  motivo?: string;
  paginas?: number;
}

export interface LoteEnviado extends JobAceito {
  id: string;
  codigo: string;
  arquivos: ArquivoLote[];
}

export interface ContadoresLote {
  recebido: number;
  processando: number;
  lido: number;
  requerRevisao: number;
  revisado: number;
  naoIdentificado: number;
  duplicado: number;
  erro: number;
  descartado: number;
}

/** Linha de `GET /lotes`. */
export interface Lote {
  id: string;
  codigo: string;
  estado: EstadoLote;
  simuladoNome: string | null;
  enviadoPor: string;
  criadoEm: string;
  totalPaginas: number;
  contadores: ContadoresLote;
}

/** `GET /lotes/{id}`; estados sem cartão podem não vir nos contadores. */
export interface LoteDetalhe {
  id: string;
  codigo: string;
  estado: EstadoLote;
  totalPaginas: number;
  jobId: string | null;
  contadores: Partial<ContadoresLote>;
  arquivos: ArquivoLote[];
  simuladoNome: string | null;
  enviadoPor: string;
  criadoEm: string;
}

export interface FiltroLotes extends ParametrosListagem {
  simuladoId?: string;
  estado?: EstadoLote;
  de?: string;
  ate?: string;
  /** `criadoEm`; padrão `-criadoEm`. */
  ordenar?: string;
}

export interface ReprocessarLoteRequest {
  apenas: EstadoCartao[];
  motivo: string;
}

export interface LoteReprocessado extends JobAceito {
  cartoes: number;
}

/* ---------- cartões ---------- */

export type ClassificacaoQuestao = 'Unica' | 'Branco' | 'Multipla' | 'Duvidosa';
export type RespostaEfetiva = 'Letra' | 'Branco' | 'Multipla' | 'Pendente';
export type OrigemResposta = 'Motor' | 'Revisao';

/** Linha de `GET /cartoes`. */
export interface Cartao {
  id: string;
  numero: number;
  estado: EstadoCartao;
  loteCodigo: string;
  pagina: number;
  alunoNome: string | null;
  matricula: string | null;
  turmaNome: string | null;
  questoesPendentes: number[];
  flagsPendentes: string[];
}

export interface FiltroCartoes extends ParametrosListagem {
  loteId?: string;
  simuladoId?: string;
  unidadeId?: string;
  turmaId?: string;
  estado?: EstadoCartao;
}

export interface MarcaBolha {
  letra: string;
  /** 0 a 1. */
  preenchimento: number;
  marcada: boolean;
  duvidosa: boolean;
  rasura: boolean;
  foraDaBolha: boolean;
}

export interface QuestaoCartao {
  numero: number;
  classificacao: ClassificacaoQuestao;
  pendente: boolean;
  resposta: RespostaEfetiva;
  letra: string | null;
  /** O que `Aceitar` aplica. */
  sugestao: { resposta: Exclude<RespostaEfetiva, 'Pendente'>; letra: string | null };
  marcas: MarcaBolha[];
}

export interface FlagCartao {
  nome: string;
  /** `null` = pendente. */
  marcada: boolean | null;
  pendente?: boolean;
  preenchimento?: number | null;
}

export interface LeituraCartao {
  confianca: number;
  confiancaAlinhamento: number;
  versaoLayout: number;
  versaoCalibracao: number;
  versaoMotor: string;
  avisos: string[];
}

/** `GET /cartoes/{id}`: nunca traz o gabarito. */
export interface CartaoDetalhe {
  id: string;
  numero: number;
  versao: number;
  estado: EstadoCartao;
  simulado: { id: string; nome: string } | null;
  aluno: { id: string; nome: string; matricula: string } | null;
  qrLido: boolean;
  leitura: LeituraCartao | null;
  questoes: QuestaoCartao[];
  flags: FlagCartao[];
  /** O mesmo objeto de um item de `GET /alertas` (adendo, Leitura 2). */
  alerta: Alerta | null;
}

/** `GET /cartoes/{id}/imagem?tipo=`. */
export type TipoImagemCartao = 'alinhada' | 'original';

/* ---------- revisão ---------- */

export interface FiltroRevisao extends ParametrosListagem {
  simuladoId?: string;
  unidadeId?: string;
  loteId?: string;
  /** Número do cartão a pular. */
  depoisDe?: number;
}

/** `GET /revisao/proximo`; 204 (corpo `null`) = fila vazia. */
export interface ProximoRevisao {
  cartaoId: string;
  numero: number;
  restantes: number;
}

export type AcaoDecisao = 'Aceitar' | 'Branco' | 'Multipla' | 'Corrigir';

export interface DecisaoRequest {
  acao: AcaoDecisao;
  /** Obrigatória em `Corrigir`. */
  letra?: string;
  versao: number;
}

export interface DecisaoResposta {
  numero: number;
  resposta: RespostaEfetiva;
  letra: string | null;
  origem: OrigemResposta;
  versao: number;
  questoesPendentes: number[];
  jobId: string | null;
}

export interface FlagsRequest {
  flags: Record<string, boolean>;
  versao: number;
}

export interface FlagsResposta {
  flags: FlagCartao[];
  versao: number;
  jobId: string | null;
}

export interface VersaoRequest {
  versao: number;
}

export interface CartaoAceito extends JobAceito {
  estado: EstadoCartao;
  versao: number;
}

export interface IdentificarRequest {
  simuladoId: string;
  alunoId: string;
  versao: number;
}

export interface DescartarRequest {
  motivo: string;
  versao: number;
}

export interface CartaoDescartado {
  estado: EstadoCartao;
  versao: number;
}

export interface TornarValidoResposta extends CartaoAceito {
  /** Cartão que valia antes; `null` quando não havia. */
  substituido: string | null;
}

export interface ReprocessarCartaoRequest {
  motivo: string;
}

export interface CartaoReprocessado extends JobAceito {
  estado: EstadoCartao;
}

/* ---------- alertas ---------- */

export type TipoAlerta = 'QrIlegivel' | 'AlunoDesconhecido' | 'Duplicado' | 'TemplateIncompativel';

export type MotivoAlerta =
  | 'naoDecodificado'
  | 'formatoInvalido'
  | 'simuladoDesconhecido'
  | 'matriculaInexistente'
  | 'templateDesconhecido'
  | 'diferenteDaProva'
  | 'tipoNaoSuportado'
  | 'simuladoDiferenteDoLote'
  | 'simuladoForaDeAplicacao'
  | 'cartaoJaRecebido';

export interface Alerta {
  id: string;
  tipo: TipoAlerta;
  motivo: MotivoAlerta;
  situacao: SituacaoAlerta;
  cartaoId: string;
  cartaoNumero: number;
  matriculaLida: string | null;
  unidadeNome: string | null;
  cartaoVersao: number;
  cartaoValidoId: string | null;
  criadoEm: string;
}

export interface FiltroAlertas extends ParametrosListagem {
  tipo?: TipoAlerta;
  /** Padrão do servidor: `Aberto`. */
  situacao?: SituacaoAlerta;
  simuladoId?: string;
  unidadeId?: string;
  loteId?: string;
}

/** `GET /alertas/resumo`. */
export interface ResumoAlertas {
  revisao: number;
  qrIlegivel: number;
  alunoDesconhecido: number;
  duplicado: number;
  templateIncompativel: number;
  erro: number;
}
