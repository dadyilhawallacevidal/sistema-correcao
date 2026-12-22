/* Textos e formatos usados pelas telas de resultados. */
import { formatarNota, formatarNumero } from '@shared/utils/formatar';
import { ClasseQuestao } from './models/resultados.model';

/** Flags do quadro do aplicador e motivos de não correção (contrato 1.5 e 5.3). */
const FLAGS: Record<string, string> = {
  ausente: 'Ausente',
  deficiente: 'Deficiente',
  abandono: 'Abandono',
  transferido: 'Transferido',
  laudadoRealizou: 'Laudado que realizou',
  laudadoNaoRealizou: 'Laudado que não realizou',
  presenteNaoRespondeu: 'Presente que não respondeu',
  gabaritoDivergente: 'Leitura e gabarito com números de questões diferentes',
  gabaritoIncompleto: 'Gabarito incompleto',
  erroDeLeitura: 'Erro na leitura do cartão',
};

export const rotuloFlag = (nome: string) => FLAGS[nome] ?? nome;

/** `motivo` pode trazer mais de uma flag. */
export const rotuloMotivo = (motivo: string | null | undefined) =>
  (motivo ?? '')
    .split(/[,;+\s]+/)
    .filter(Boolean)
    .map(rotuloFlag)
    .join(', ');

export const CLASSES: Record<ClasseQuestao, { rotulo: string; simbolo: string; tom: string }> = {
  Acerto: { rotulo: 'Acerto', simbolo: '✓', tom: 'success' },
  Erro: { rotulo: 'Erro', simbolo: '✕', tom: 'danger' },
  Branco: { rotulo: 'Em branco', simbolo: '○', tom: 'neutral' },
  Rasura: { rotulo: 'Rasura', simbolo: '‼', tom: 'warning' },
  Anulada: { rotulo: 'Anulada', simbolo: '⊘', tom: 'info' },
};

/** Pontos com até 3 casas, sem zeros à direita. */
export const pontos = (valor: number) =>
  formatarNumero(valor, Number.isInteger(valor) ? 0 : (String(valor).split('.')[1]?.length ?? 0));

/** A nota máxima só aparece quando os pesos não somam 10. */
export const notaDe = (nota: number | null, maxima: number | null) =>
  nota === null || maxima === 10
    ? formatarNota(nota)
    : `${formatarNota(nota)} / ${formatarNota(maxima)}`;
