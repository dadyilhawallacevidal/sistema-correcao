import { AvisoDeLayout } from '../models/desenho.model';

/** Dos avisos da versão, só o alinhamento fraco impede publicar (api-desenho.md, "Avisos"). */
export const impedePublicar = (avisos: readonly AvisoDeLayout[]): boolean =>
  avisos.some((a) => a.codigo === 'alinhamento-fraco');
