import { Opcao } from './campo.model';

export interface Coluna<T> {
  titulo: string;
  texto: (item: T) => string;
  detalhe?: (item: T) => string;
  /** Desenha logo ou sigla antes do texto. */
  marca?: (item: T) => { nome: string; logoUrl?: string | null; cor?: string };
  /** Classe de `.pill-*`; quando presente, o texto vira pílula. */
  pill?: (item: T) => string;
  /** Campo de `ordenar` do contrato; o cabeçalho vira botão (crescente, decrescente, padrão). */
  ordenar?: string;
  /** Coluna numérica, alinhada à direita. */
  num?: boolean;
}

export interface AcaoLinha<T> {
  rotulo: string | ((item: T) => string);
  executar: (item: T) => void;
  visivel?: (item: T) => boolean;
}

export interface FiltroSelect {
  nome: string;
  rotulo: string;
  /** Ignoradas em filtro de data. */
  opcoes: Opcao<string>[];
  tipo?: 'select' | 'data';
  valorInicial?: string;
}

export const FILTRO_SITUACAO: FiltroSelect = {
  nome: 'ativo',
  rotulo: 'Situação',
  opcoes: [
    { valor: '', rotulo: 'Todas' },
    { valor: 'true', rotulo: 'Ativos' },
    { valor: 'false', rotulo: 'Inativos' },
  ],
};
