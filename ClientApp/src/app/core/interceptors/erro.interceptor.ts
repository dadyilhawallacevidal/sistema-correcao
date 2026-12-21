import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { lerProblema } from '@shared/models/problema.model';
import { ToastService } from '@shared/services/toast.service';
import { AuthService } from '../services/auth.service';
import { SEM_TOAST } from './contexto';

export const erroInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const toast = inject(ToastService);
  const auth = inject(AuthService);

  return next(req).pipe(
    catchError((erro) => {
      const problema = lerProblema(erro);
      if (problema.codigo === 'troca-senha-obrigatoria') {
        auth.trocaPendente.set(true);
        void router.navigate(['/trocar-senha']);
      } else if (problema.codigo === 'cliente-ativo-obrigatorio') {
        void router.navigate(['/selecionar-cliente']);
      } else if (!req.context.get(SEM_TOAST) && problema.status !== 401) {
        // Validação com `errors` é tratada no formulário.
        if (!(problema.status === 400 && problema.errors)) {
          const espera = erro instanceof HttpErrorResponse ? erro.headers.get('Retry-After') : null;
          const texto = [problema.title, problema.detail].filter(Boolean).join(' ');
          toast.erro(espera ? `${texto} Tente novamente em ${espera} s.` : texto);
        }
      }
      return throwError(() => erro);
    }),
  );
};
