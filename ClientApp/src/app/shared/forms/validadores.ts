import { AbstractControl, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { COR_REGEX, contraste } from '../utils/cor';

export const SLUG_REGEX = /^[a-z0-9]+(-[a-z0-9]+)*$/;
export const DOMINIO_REGEX = /^(?=.{1,253}$)[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)*$/;

export const validadoresNome = [Validators.required, Validators.minLength(3), Validators.maxLength(150)];
export const validadoresEmail = [Validators.required, Validators.email, Validators.maxLength(254)];
export const validadoresSlug = [
  Validators.required,
  Validators.minLength(3),
  Validators.maxLength(50),
  Validators.pattern(SLUG_REGEX),
];
/** O envio normaliza para minúsculas, então a comparação também normaliza. */
export const dominioValido: ValidatorFn = (c) => {
  const v = ((c.value as string | null) ?? '').trim().toLowerCase();
  return !v || DOMINIO_REGEX.test(v) ? null : { pattern: true };
};

/** `#RRGGBB` com contraste ≥ 4,5:1 sobre branco (cor do menu, texto claro). */
export const corPrimariaValida: ValidatorFn = (c: AbstractControl): ValidationErrors | null => {
  const valor = (c.value as string | null) ?? '';
  if (!valor) return null;
  if (!COR_REGEX.test(valor)) return { cor: true };
  return contraste(valor, '#ffffff') >= 4.5 ? null : { contraste: true };
};

export const corValida: ValidatorFn = (c) =>
  !c.value || COR_REGEX.test(c.value as string) ? null : { cor: true };

/** Contrato 3.4: 10–128, maiúscula, minúscula e dígito. */
export const politicaSenha: ValidatorFn = (c) => {
  const v = (c.value as string | null) ?? '';
  if (!v) return null;
  const ok = v.length >= 10 && v.length <= 128 && /[A-Z]/.test(v) && /[a-z]/.test(v) && /\d/.test(v);
  return ok ? null : { politicaSenha: true };
};
