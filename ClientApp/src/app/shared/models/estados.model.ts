/* Máquinas de estado do contrato do piloto (seção 2). Os modelos das features reexportam daqui. */

export type SituacaoSimulado = 'Rascunho' | 'EmAplicacao' | 'Encerrado';

export type EstadoCartao =
  | 'Recebido'
  | 'Processando'
  | 'Lido'
  | 'RequerRevisao'
  | 'Revisado'
  | 'NaoIdentificado'
  | 'Duplicado'
  | 'Erro'
  | 'Descartado';

export type EstadoLote =
  'Recebido' | 'Dividindo' | 'Lendo' | 'Concluido' | 'ConcluidoComPendencias' | 'Falhou';

export type EstadoJob = 'NaFila' | 'Processando' | 'Concluido' | 'Falhou';

export type SituacaoTemplate = 'Rascunho' | 'Ativo' | 'Arquivado';

export type SituacaoLayout = 'Extraindo' | 'Rascunho' | 'Publicada' | 'Arquivada' | 'Falhou';

export type EstadoImportacao =
  'Enviada' | 'Validando' | 'Validada' | 'Importando' | 'Concluida' | 'Falhou' | 'Cancelada';

export type SituacaoAluno = 'Ativo' | 'Transferido' | 'Abandono' | 'Deficiente';

export type SituacaoAlerta = 'Aberto' | 'Resolvido' | 'Descartado';

/** `SemCartao` só existe na resposta da API. */
export type SituacaoResultado = 'Corrigido' | 'NaoCorrigido' | 'Pendente' | 'Erro' | 'SemCartao';
