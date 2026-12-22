/*
 * PROPOSTA, fora do contrato v1: o item 71 (`/resumo`) não traz o acerto por
 * questão e nenhum outro endpoint o agrega. O campo é opcional: sem ele a tela
 * apenas não desenha o gráfico.
 */
import { ResumoSimulado } from './models/resultados.model';

export interface AcertoQuestao {
  numero: number;
  disciplina: string;
  /** Quem pontuou na questão (acerto ou anulada), entre os `Corrigido`. */
  acertos: number;
  total: number;
  anulada: boolean;
}

export interface ResumoComQuestoes extends ResumoSimulado {
  questoes?: AcertoQuestao[];
}
