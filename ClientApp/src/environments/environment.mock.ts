import { mockInterceptor } from '../app/mock/mock.interceptor';
import { Ambiente } from './ambiente.model';

/** Sem backend: a API do contrato v1 é respondida em memória. */
export const environment: Ambiente = {
  producao: false,
  apiUrl: '/api/v1',
  dominio: 'manaus.correcao.inove.app',
  permitirDominioNaUrl: true,
  interceptores: [mockInterceptor],
};
