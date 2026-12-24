import { AvisoDeImportacao, AvisoDeLayout } from '../models/desenho.model';

/**
 * Impede publicar: o alinhamento fraco (pelo código, desde a 001) ou um aviso que o servidor
 * marcou como `bloqueante`, como os da conferência da leitura.
 */
export const bloqueia = (a: AvisoDeLayout): boolean =>
  a.codigo === 'alinhamento-fraco' || !!a.bloqueante;

export const impedePublicar = (avisos: readonly AvisoDeLayout[]): boolean => avisos.some(bloqueia);

/** Aviso de importação que só informa: nada ficou de fora. */
export const informativo = (a: AvisoDeImportacao): boolean => a.codigo === 'master-conferido';
