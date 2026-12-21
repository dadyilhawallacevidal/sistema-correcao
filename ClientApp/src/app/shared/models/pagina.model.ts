/** Contrato 1.3: paginação, busca e ordenação. */
export interface Pagina<T> {
  itens: T[];
  total: number;
  pagina: number;
  tamanho: number;
}

export interface ParametrosListagem {
  pagina?: number;
  tamanho?: number;
  busca?: string;
  ordenar?: string;
  [filtro: string]: string | number | boolean | undefined;
}

export const TAMANHO_PADRAO = 20;
export const TAMANHO_MAXIMO = 100;
