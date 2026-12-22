/* Contrato do piloto: seções 1.3, 2.1 e 3.3 (itens 36 a 49). */
import { SituacaoSimulado } from '@shared/models/estados.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { SimuladoRef } from '@shared/models/referencias.model';

export type { SituacaoSimulado };

/** Linha de `GET /simulados`. */
export interface Simulado extends SimuladoRef {
  /** `false` = excluído. */
  ativo: boolean;
  periodoInicio: string;
  periodoFim: string;
  quantidadeTurmas: number;
  qtdQuestoes: number | null;
  cartoesLidos: number;
  participantes: number;
}

export interface TurmaDoSimulado {
  id: string;
  nome: string;
  unidadeNome: string;
  alunos: number;
}

export interface Pendencias {
  revisao: number;
  alertas: number;
  erros: number;
}

/** `GET /simulados/{id}`. */
export interface SimuladoDetalhe extends SimuladoRef {
  periodoInicio: string;
  periodoFim: string;
  turmas: TurmaDoSimulado[];
  temProva: boolean;
  gabaritoCompleto: boolean;
  pendencias: Pendencias;
  cartoesLidos: number;
  pendenciasRevisao: number;
  /** `false` = excluído: o `GET` responde, mas toda escrita dá 409. */
  ativo: boolean;
  criadoEm: string;
  atualizadoEm: string;
}

export interface SimuladoPayload {
  nome: string;
  anoLetivo: number;
  periodoInicio: string;
  periodoFim: string;
  turmaIds: string[];
}

export interface FiltroSimulados extends ParametrosListagem {
  anoLetivo?: number;
  situacao?: SituacaoSimulado;
  /** Padrão do servidor: `true`. */
  ativo?: boolean;
  /** `nome`, `periodoInicio` ou `criadoEm`; `-` = decrescente. */
  ordenar?: string;
}

/** 409 `pendencias` pede nova chamada com `confirmarPendencias: true`. */
export interface TransicaoRequest {
  para: SituacaoSimulado;
  confirmarPendencias?: boolean;
}

/* ---------- prova e gabarito ---------- */

export type Letra = 'A' | 'B' | 'C' | 'D' | 'E';
export const LETRAS_GABARITO: Letra[] = ['A', 'B', 'C', 'D', 'E'];

export interface ProvaQuestao {
  numero: number;
  gabarito: Letra | null;
  disciplina: string;
  assunto: string | null;
  peso: number | null;
  anulada: boolean;
}

/** `GET /simulados/{id}/prova` (404 sem prova). */
export interface Prova {
  templateId: string;
  templateNome: string;
  qtdAlternativas: number;
  qtdQuestoes: number;
  layoutVersaoId: string | null;
  pesoTotal: number | null;
  questoes: ProvaQuestao[];
}

/** `PUT /simulados/{id}/prova`. Erros por linha em `errors["questoes[4].gabarito"]`. */
export interface ProvaPayload {
  templateId: string;
  qtdAlternativas: number;
  qtdQuestoes: number;
  questoes: ProvaQuestao[];
}

/** Só os campos enviados mudam; `motivo` é obrigatório em `EmAplicacao`. */
export interface QuestaoPatch {
  gabarito?: Letra;
  peso?: number | null;
  anulada?: boolean;
  disciplina?: string;
  assunto?: string | null;
  motivo?: string;
}

export interface QuestaoPatchResposta {
  questao: Partial<ProvaQuestao> & { numero: number };
  /** Presente no 202 (há cartões: recalcula). */
  jobId?: string | null;
}

export interface HistoricoQuestao {
  numero: number;
  campo: 'Gabarito' | 'Peso' | 'Anulada' | 'Disciplina' | 'Assunto';
  valorAnterior: string | null;
  valorNovo: string | null;
  motivo: string;
  usuarioNome: string;
  em: string;
}

/* ---------- documentos ---------- */

export type TipoDocumento = 'Cartoes' | 'ListaPresenca';

export interface GerarDocumentosRequest {
  tipo: TipoDocumento;
  /** Vazio = todas. */
  turmaIds: string[];
}

export interface Documento {
  id: string;
  tipo: TipoDocumento;
  turmaId: string;
  turmaNome: string;
  unidadeNome: string;
  paginas: number;
  tamanhoBytes: number;
  geradoEm: string;
  desatualizado: boolean;
}
