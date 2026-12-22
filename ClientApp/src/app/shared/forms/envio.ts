import { HttpContext, HttpContextToken } from '@angular/common/http';
import { signal } from '@angular/core';
import { FormGroup } from '@angular/forms';
import { Observable } from 'rxjs';
import { lerProblema } from '../models/problema.model';
import { aplicarErrosServidor } from './erros';

/** Requisição de um formulário: o 400 com `errors` é mostrado nos campos, não em toast. */
export const FORMULARIO = new HttpContextToken(() => false);

/** Ciclo de envio comum aos formulários: validar, travar e devolver erros aos campos. */
export class Envio {
  readonly salvando = signal(false);
  /** Mensagens de validação sem campo correspondente. */
  readonly erros = signal('');

  executar<T>(form: FormGroup, operacao: (context: HttpContext) => Observable<T>, sucesso: (resultado: T) => void): void {
    if (form.invalid) {
      form.markAllAsTouched();
      return;
    }
    this.salvando.set(true);
    this.erros.set('');
    operacao(new HttpContext().set(FORMULARIO, true)).subscribe({
      next: (resultado) => {
        this.salvando.set(false);
        form.markAsPristine();
        sucesso(resultado);
      },
      // Os demais erros (409, 403, 5xx) já viram toast no interceptor.
      error: (erro) => {
        this.salvando.set(false);
        this.erros.set(aplicarErrosServidor(form, lerProblema(erro)).join(' '));
      },
    });
  }
}
