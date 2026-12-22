import {
  EstadoCartao,
  EstadoImportacao,
  EstadoJob,
  EstadoLote,
  SituacaoAlerta,
  SituacaoAluno,
  SituacaoLayout,
  SituacaoResultado,
  SituacaoSimulado,
  SituacaoTemplate,
} from '@shared/models/estados.model';
import { Opcao } from '@shared/models/campo.model';

/* Rótulo e cor (classe `.pill-*`, que usa os tokens) de cada estado do contrato. */

type Tom = 'success' | 'warning' | 'danger' | 'info' | 'neutral';
type Tabela<E extends string> = Record<E, [rotulo: string, tom: Tom]>;

interface Maquinas {
  simulado: SituacaoSimulado;
  lote: EstadoLote;
  cartao: EstadoCartao;
  job: EstadoJob;
  template: SituacaoTemplate;
  layout: SituacaoLayout;
  importacao: EstadoImportacao;
  aluno: SituacaoAluno;
  alerta: SituacaoAlerta;
  resultado: SituacaoResultado;
}

export type Maquina = keyof Maquinas;
export type EstadoDe<M extends Maquina> = Maquinas[M];

const ESTADOS: { [M in Maquina]: Tabela<Maquinas[M]> } = {
  simulado: {
    Rascunho: ['Rascunho', 'neutral'],
    EmAplicacao: ['Em aplicação', 'info'],
    Encerrado: ['Encerrado', 'success'],
  },
  lote: {
    Recebido: ['Recebido', 'neutral'],
    Dividindo: ['Separando páginas', 'info'],
    Lendo: ['Lendo', 'info'],
    Concluido: ['Concluído', 'success'],
    ConcluidoComPendencias: ['Com pendências', 'warning'],
    Falhou: ['Falhou', 'danger'],
  },
  cartao: {
    Recebido: ['Recebido', 'neutral'],
    Processando: ['Processando', 'info'],
    Lido: ['Lido', 'success'],
    RequerRevisao: ['Requer revisão', 'warning'],
    Revisado: ['Revisado', 'success'],
    NaoIdentificado: ['Não identificado', 'danger'],
    Duplicado: ['Duplicado', 'warning'],
    Erro: ['Erro', 'danger'],
    Descartado: ['Descartado', 'neutral'],
  },
  job: {
    NaFila: ['Na fila', 'neutral'],
    Processando: ['Processando', 'info'],
    Concluido: ['Concluído', 'success'],
    Falhou: ['Falhou', 'danger'],
  },
  template: {
    Rascunho: ['Rascunho', 'neutral'],
    Ativo: ['Ativo', 'success'],
    Arquivado: ['Arquivado', 'warning'],
  },
  layout: {
    Extraindo: ['Extraindo', 'info'],
    Rascunho: ['Rascunho', 'neutral'],
    Publicada: ['Publicada', 'success'],
    Arquivada: ['Arquivada', 'warning'],
    Falhou: ['Falhou', 'danger'],
  },
  importacao: {
    Enviada: ['Enviada', 'neutral'],
    Validando: ['Validando', 'info'],
    Validada: ['Validada', 'warning'],
    Importando: ['Importando', 'info'],
    Concluida: ['Concluída', 'success'],
    Falhou: ['Falhou', 'danger'],
    Cancelada: ['Cancelada', 'neutral'],
  },
  aluno: {
    Ativo: ['Ativo', 'success'],
    Transferido: ['Transferido', 'neutral'],
    Abandono: ['Abandono', 'warning'],
    Deficiente: ['Deficiente', 'info'],
  },
  alerta: {
    Aberto: ['Aberto', 'warning'],
    Resolvido: ['Resolvido', 'success'],
    Descartado: ['Descartado', 'neutral'],
  },
  resultado: {
    Corrigido: ['Corrigido', 'success'],
    NaoCorrigido: ['Não corrigido', 'neutral'],
    Pendente: ['Pendente', 'warning'],
    Erro: ['Erro', 'danger'],
    SemCartao: ['Sem cartão', 'neutral'],
  },
};

const entrada = (maquina: Maquina, estado: string): [string, Tom] =>
  (ESTADOS[maquina] as Record<string, [string, Tom]>)[estado] ?? [estado, 'neutral'];

export function rotuloEstado<M extends Maquina>(maquina: M, estado: EstadoDe<M>): string {
  return entrada(maquina, estado)[0];
}

export function classeEstado<M extends Maquina>(maquina: M, estado: EstadoDe<M>): string {
  return `pill-${entrada(maquina, estado)[1]}`;
}

/** Opções de `<select>` para filtrar por estado, com "Todos" primeiro. */
export function opcoesEstado(maquina: Maquina, todos = 'Todos'): Opcao<string>[] {
  return [
    { valor: '', rotulo: todos },
    ...Object.entries(ESTADOS[maquina] as Record<string, [string, Tom]>).map(
      ([valor, [rotulo]]) => ({ valor, rotulo }),
    ),
  ];
}
