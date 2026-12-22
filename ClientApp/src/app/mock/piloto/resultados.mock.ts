/* Esqueleto do módulo Resultados: o executor completa (contrato 3.5, itens 68 a 74). */
import { ModuloMock } from './apoio-mock';

export type EstadoResultados = Record<string, never>;

export const resultadosMock: ModuloMock<EstadoResultados> = {
  nome: 'resultados',
  semear: () => ({}),
  rotas: [],
};
