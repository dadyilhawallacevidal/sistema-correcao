import { EstadoJob } from './estados.model';

export type { EstadoJob };

/* Contrato do piloto, seções 1.6 e 3.6. */

export type TipoJob =
  | 'ValidarImportacao'
  | 'ImportarAlunos'
  | 'ExtrairLayout'
  | 'GerarCartoes'
  | 'GerarListaPresenca'
  | 'ProcessarLote'
  | 'LerCartao'
  | 'CorrigirSimulado'
  | 'RenderizarDesenho';

export const NOME_JOB: Record<TipoJob, string> = {
  ValidarImportacao: 'Validação da importação',
  ImportarAlunos: 'Importação de alunos',
  ExtrairLayout: 'Extração do layout',
  GerarCartoes: 'Geração de cartões',
  GerarListaPresenca: 'Geração da lista de presença',
  ProcessarLote: 'Processamento do lote',
  LerCartao: 'Leitura de cartão',
  CorrigirSimulado: 'Correção do simulado',
  RenderizarDesenho: 'Geração do cartão desenhado',
};

export interface ReferenciaJob {
  tipo: string;
  id: string;
}

export interface Job {
  id: string;
  tipo: TipoJob;
  estado: EstadoJob;
  referencia?: ReferenciaJob | null;
  total: number;
  processados: number;
  falhas: number;
  erro: string | null;
  tentativas?: number;
  criadoEm?: string;
  atualizadoEm?: string;
  concluidoEm?: string | null;
}

/** Corpo das respostas 202 (operação longa). */
export interface JobAceito {
  jobId: string;
}

export interface JobReprocessado extends JobAceito {
  estado: EstadoJob;
}

export const jobTerminado = (job: Pick<Job, 'estado'>): boolean =>
  job.estado === 'Concluido' || job.estado === 'Falhou';
