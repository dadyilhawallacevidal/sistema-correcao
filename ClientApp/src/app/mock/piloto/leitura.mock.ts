/* Esqueleto do módulo Leitura: o executor completa (contrato 3.4, itens 50 a 67). */
import { ModuloMock } from './apoio-mock';

export type EstadoLeitura = Record<string, never>;

export const leituraMock: ModuloMock<EstadoLeitura> = {
  nome: 'leitura',
  semear: () => ({}),
  rotas: [],
};
