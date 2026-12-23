/*
 * Massa fictícia comum aos módulos. Os ids são estáveis: um módulo referencia o
 * que o outro semeia. Acrescente o que precisar no seu mock, sem trocar estes.
 */
import { IDS, id } from '../mock-dados';

export const IDS_PILOTO = {
  turmaB: id(1001),
  turmaA: id(1002),
  alunoAna: id(1101),
  alunoBruno: id(1102),
  alunoCarla: id(1103),
  template44: id(2001),
  templateDesenhado: id(2070),
  simulado7: id(3001),
  lote1: id(4001),
  jobConcluido: id(5001),
  jobFalho: id(5002),
};

/** Tenant e unidade donos da massa: SEMED Manaus, E.M. Monte Alegre. */
export const TENANT_PILOTO = IDS.manaus;
export const UNIDADE_PILOTO = IDS.monteAlegre;
export const DATA_PILOTO = '2027-02-01T12:00:00Z';
