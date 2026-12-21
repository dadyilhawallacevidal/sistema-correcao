import { Opcao } from './campo.model';

export interface Coluna<T> {
  titulo: string;
  texto: (item: T) => string;
  detalhe?: (item: T) => string;
  /** Desenha logo ou sigla antes do texto. */
  marca?: (item: T) => { nome: string; logoUrl?: string | null; cor?: string };
  /** Classe de `.pill-*`; quando presente, o texto vira pílula. */
  pill?: (item: T) => string;
}

export interface AcaoLinha<T> {
  rotulo: string | ((item: T) => string);
  executar: (item: T) => void;
  visivel?: (item: T) => boolean;
}

export interface FiltroSelect {
  nome: string;
  rotulo: string;
  opcoes: Opcao<string>[];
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
