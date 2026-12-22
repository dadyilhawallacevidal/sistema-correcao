import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { FORMULARIO } from '@shared/forms/envio';
import { lerProblema } from '@shared/models/problema.model';
import { ToastService } from '@shared/services/toast.service';
import { AuthService } from '../services/auth.service';
import { SEM_TOAST } from './contexto';

export const erroInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const toast = inject(ToastService);
  const auth = inject(AuthService);

  return next(req).pipe(
    catchError((erro) =>
      erro instanceof HttpErrorResponse && erro.error instanceof Blob
        ? from(lerCorpo(erro, erro.error)).pipe(switchMap((lido) => throwError(() => lido)))
        : throwError(() => erro),
    ),
    catchError((erro) => {
      const problema = lerProblema(erro);
      if (problema.codigo === 'troca-senha-obrigatoria') {
        auth.trocaPendente.set(true);
        void router.navigate(['/trocar-senha']);
      } else if (problema.codigo === 'cliente-ativo-obrigatorio') {
        void router.navigate(['/selecionar-cliente']);
      } else if (!req.context.get(SEM_TOAST) && problema.status !== 401) {
        // Só num envio de formulário o 400 com `errors` vai para os campos.
        if (!(problema.status === 400 && problema.errors && req.context.get(FORMULARIO))) {
          const espera = erro instanceof HttpErrorResponse ? erro.headers.get('Retry-After') : null;
          const campos = Object.values(problema.errors ?? {}).flat();
          const texto = [problema.title, problema.detail, ...campos].filter(Boolean).join(' ');
          toast.erro(espera ? `${texto} Tente novamente em ${espera} s.` : texto);
        }
      }
      return throwError(() => erro);
    }),
  );
};

/** Download (`responseType: 'blob'`): devolve o erro com o JSON já lido. */
async function lerCorpo(erro: HttpErrorResponse, corpo: Blob): Promise<HttpErrorResponse> {
  let lido: unknown = null;
  try {
    lido = JSON.parse(await corpo.text());
  } catch {
    // Corpo que não é JSON (proxy, HTML de erro): fica sem detalhes.
  }
  return new HttpErrorResponse({
    error: lido,
    status: erro.status,
    statusText: erro.statusText,
    headers: erro.headers,
    url: erro.url ?? undefined,
  });
}
