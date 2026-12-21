import { ChangeDetectorRef, effect, inject } from '@angular/core';
import { AbstractControl } from '@angular/forms';

/**
 * Componentes OnPush precisam ser marcados quando o formulário muda fora de um
 * evento do próprio template (erros do servidor, `markAllAsTouched`, carga).
 */
export function acompanharFormulario(formulario: () => AbstractControl): void {
  const cdr = inject(ChangeDetectorRef);
  effect((aoLimpar) => {
    const assinatura = formulario().events.subscribe(() => cdr.markForCheck());
    cdr.markForCheck();
    aoLimpar(() => assinatura.unsubscribe());
  });
}
