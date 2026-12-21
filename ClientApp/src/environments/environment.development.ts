import { Ambiente } from './ambiente.model';

/** Desenvolvimento contra a API real, via `proxy.conf.json`. */
export const environment: Ambiente = {
  producao: false,
  apiUrl: '/api/v1',
  dominio: null,
  permitirDominioNaUrl: true,
  interceptores: [],
};
