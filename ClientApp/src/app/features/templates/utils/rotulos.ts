import { OrigemLayout, TipoTemplate } from '../models/templates.model';

export const ROTULO_TIPO: Record<TipoTemplate, string> = {
  Prova: 'Prova',
  Qse: 'Questionário (QSE)',
  Discursivo: 'Discursivo',
};

export const ROTULO_ORIGEM: Record<OrigemLayout, string> = {
  Extracao: 'Extração',
  CargaInicial: 'Carga inicial',
  Desenho: 'Desenho',
};

export const TIPOS = Object.entries(ROTULO_TIPO).map(([valor, rotulo]) => ({ valor, rotulo }));
