import { Ambiente } from './ambiente.model';

export const environment: Ambiente = {
  producao: true,
  apiUrl: '/api/v1',
  dominio: null,
  permitirDominioNaUrl: false,
  interceptores: [],
};
