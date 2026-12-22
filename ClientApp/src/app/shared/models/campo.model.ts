export interface Opcao<V = string | boolean | null> {
  valor: V;
  rotulo: string;
}

export interface CampoConfig {
  /** Caminho do controle no formulário (aceita `grupo.campo`). */
  nome: string;
  rotulo: string;
  tipo?: 'text' | 'email' | 'password' | 'select' | 'checkbox' | 'number' | 'date' | 'textarea';
  opcoes?: Opcao[];
  /** Sugestões livres (datalist) para campos de texto. */
  sugestoes?: string[];
  ajuda?: string;
  autocomplete?: string;
  inteira?: boolean;
}
