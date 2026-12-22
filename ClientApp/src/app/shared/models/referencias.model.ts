import { SituacaoSimulado, SituacaoTemplate } from './estados.model';

/*
 * Parte comum das representações que os seletores compartilhados precisam. Os
 * modelos completos ficam em `features/<modulo>/models/` e estendem estes.
 */

export interface UnidadeRef {
  id: string;
  nome: string;
  codigo?: number;
  codigoInep: string | null;
}

export interface TurmaRef {
  id: string;
  codigo: number;
  unidadeId: string;
  unidadeNome: string;
  anoLetivo: number;
  serie: string;
  nome: string;
  turno: 'Matutino' | 'Vespertino' | 'Noturno' | 'Integral';
}

export interface AlunoRef {
  id: string;
  matricula: string;
  nome: string;
  turmaId: string;
  /** Vem na listagem e no `GET /alunos/{id}`. */
  turmaNome?: string;
}

export interface TemplateRef {
  id: string;
  codigoQr: number;
  nome: string;
  qtdQuestoes: number;
  qtdAlternativas: number;
  situacao: SituacaoTemplate;
}

export interface SimuladoRef {
  id: string;
  codigo: number;
  nome: string;
  anoLetivo: number;
  situacao: SituacaoSimulado;
}
