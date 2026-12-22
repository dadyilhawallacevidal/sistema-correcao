/* Contrato do piloto: seções 1.5, 3.5 (itens 68 a 74) e 5. */
import { SituacaoResultado } from '@shared/models/estados.model';
import { ParametrosListagem } from '@shared/models/pagina.model';

export type { SituacaoResultado };

export type ClasseQuestao = 'Acerto' | 'Erro' | 'Branco' | 'Rasura' | 'Anulada';

/** Contadores e nota são `null` quando não `Corrigido`. */
export interface Desempenho {
  situacao: SituacaoResultado;
  nota: number | null;
  notaMaxima: number | null;
  acertos: number | null;
  erros: number | null;
  brancos: number | null;
  rasuras: number | null;
  anuladas: number | null;
}

export interface DisciplinaAluno {
  disciplina: string;
  nota: number;
  acertos: number;
  erros: number;
  brancos: number;
  rasuras: number;
  anuladas: number;
  pontos: number;
  pontosPossiveis: number;
}

/** Linha de `GET /simulados/{id}/resultados` (identificada por `alunoId`). */
export interface ResultadoAluno extends Desempenho {
  alunoId: string;
  matricula: string;
  nome: string;
  turmaNome: string;
  motivo: string | null;
  cartaoId: string | null;
  disciplinas: DisciplinaAluno[];
}

export interface FiltroResultados extends ParametrosListagem {
  unidadeId?: string;
  turmaId?: string;
  situacao?: SituacaoResultado;
  /** `nome`, `nota` ou `matricula`; `-` = decrescente. */
  ordenar?: string;
}

export interface QuestaoResultado {
  numero: number;
  disciplina: string;
  resposta: string | null;
  gabarito: string | null;
  classe: ClasseQuestao;
  peso: number | null;
  pontos: number;
  revisada: boolean;
}

/** `GET /simulados/{id}/resultados/{alunoId}`. */
export interface ResultadoDetalhe extends Desempenho {
  aluno: { id: string; nome: string; matricula: string };
  turmaNome: string;
  unidadeNome: string;
  motivo: string | null;
  cartaoId: string | null;
  flags: string[];
  disciplinas: DisciplinaAluno[];
  questoes: QuestaoResultado[];
  calculadoEm: string | null;
}

/** Faixas de `nota / notaMaxima × 10`: [0,2) [2,4) [4,6) [6,8) [8,10]. */
export type Distribuicao = [number, number, number, number, number];
export const FAIXAS_DISTRIBUICAO = ['0 a 2', '2 a 4', '4 a 6', '6 a 8', '8 a 10'];

export interface MediaDisciplina {
  disciplina: string;
  media: number | null;
}

/** Acerto de uma questão no `/resumo` (adendo 1); os contadores são só dos `Corrigido`. */
export interface QuestaoResumo {
  numero: number;
  disciplina: string;
  gabarito: string | null;
  /** Quem pontuou na questão: acerto ou anulada. */
  acertos: number;
  erros: number;
  brancos: number;
  rasuras: number;
  /** De 0 a 100; `null` enquanto não houver cartão corrigido. */
  percentualAcerto: number | null;
  anulada: boolean;
}

/** `GET /simulados/{id}/resumo`. */
export interface ResumoSimulado {
  participantes: number;
  corrigidos: number;
  naoCorrigidos: number;
  pendentes: number;
  semCartao: number;
  erros: number;
  media: number | null;
  menor: number | null;
  maior: number | null;
  notaMaxima: number | null;
  distribuicao: Distribuicao;
  disciplinas: MediaDisciplina[];
  pendencias: { revisao: number; alertas: number; erros: number };
  recalculando: boolean;
  /** Vazia quando o simulado não tem prova. */
  questoes: QuestaoResumo[];
}

export interface ResumoGrupo {
  nome: string;
  participantes: number;
  corrigidos: number;
  media: number | null;
  distribuicao: Distribuicao;
  disciplinas: MediaDisciplina[];
}

/** `GET /simulados/{id}/resumo/turmas` (`ordenar`: `nome`, `media`). */
export interface ResumoTurma extends ResumoGrupo {
  turmaId: string;
  unidadeNome: string;
}

/** `GET /simulados/{id}/resumo/unidades`. */
export interface ResumoUnidade extends ResumoGrupo {
  unidadeId: string;
}
