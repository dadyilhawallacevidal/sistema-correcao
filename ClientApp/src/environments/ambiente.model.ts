import { HttpInterceptorFn } from '@angular/common/http';

export interface Ambiente {
  producao: boolean;
  /** Base da API (contrato v1). */
  apiUrl: string;
  /** Domínio enviado à API no lugar do hostname do navegador (útil em localhost). */
  dominio: string | null;
  /** Aceita `?dominio=` na URL para testar identidades fora de produção. */
  permitirDominioNaUrl: boolean;
  /** Interceptores exclusivos do ambiente (o mock entra por aqui). */
  interceptores: HttpInterceptorFn[];
}
