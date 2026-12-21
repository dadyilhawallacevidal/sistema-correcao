import { TEMA_PADRAO, Tema } from '../models/tema.model';
import { COR_REGEX, contraste, misturar } from './cor';

/**
 * Deriva os tokens do esboço a partir das duas cores do contrato
 * (primária = menu; secundária = destaque).
 */
export function variaveisDoTema(tema: Tema | null | undefined): Record<string, string> {
  const primaria = cor(tema?.corPrimaria, TEMA_PADRAO.corPrimaria);
  const destaque = cor(tema?.corSecundaria, TEMA_PADRAO.corSecundaria);
  const clara = misturar(primaria, '#ffffff', 0.85);
  return {
    '--brand-primary': primaria,
    '--brand-primary-strong': contraste(clara, '#ffffff') >= 4.5 ? clara : primaria,
    '--brand-dark': misturar(primaria, '#000000', 0.82),
    '--brand-dark-soft': misturar(primaria, '#ffffff', 0.8),
    '--brand-tint': misturar(primaria, '#ffffff', 0.1),
    '--brand-accent': destaque,
    '--on-brand-muted': misturar(primaria, '#ffffff', 0.35),
    '--on-accent': contraste(destaque, '#1b1b1b') >= contraste(destaque, '#ffffff') ? '#1b1b1b' : '#ffffff',
  };
}

function cor(valor: string | null | undefined, padrao: string): string {
  return valor && COR_REGEX.test(valor) ? valor : padrao;
}
