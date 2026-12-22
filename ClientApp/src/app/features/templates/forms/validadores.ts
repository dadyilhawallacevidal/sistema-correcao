import { ValidatorFn, Validators } from '@angular/forms';

const inteiro: ValidatorFn = (c) =>
  c.value === null || Number.isInteger(c.value) ? null : { inteiro: true };

export const inteiroEntre = (minimo: number, maximo: number): ValidatorFn[] => [
  Validators.required,
  Validators.min(minimo),
  Validators.max(maximo),
  inteiro,
];
