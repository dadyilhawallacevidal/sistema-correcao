import { HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { environment } from '@env/environment';
import { lerProblema } from '@shared/models/problema.model';
import { AuthService } from '../services/auth.service';

const ANONIMAS = ['/publico/', '/auth/login', '/auth/refresh'];

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiUrl) || ANONIMAS.some((r) => req.url.includes(r))) {
    return next(req);
  }
  const auth = inject(AuthService);
  const enviado = auth.token();
  const comToken = (r: HttpRequest<unknown>) => {
    const token = auth.token();
    return token ? r.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : r;
  };

  return next(comToken(req)).pipe(
    catchError((erro) => {
      const problema = lerProblema(erro);
      // Senha atual errada também é 401, mas não é sessão expirada.
      if (problema.status !== 401 || problema.codigo === 'credenciais-invalidas') {
        return throwError(() => erro);
      }
      if (!auth.temRefresh()) {
        auth.expirar();
        return throwError(() => erro);
      }
      // Outra chamada já renovou enquanto esta voava: só repetir.
      if (auth.token() !== enviado) return next(comToken(req));
      return auth.renovar().pipe(
        catchError((falha) => {
          if (lerProblema(falha).status !== 401) return throwError(() => falha);
          // Sessão encerrada: o 401 original não vira toast, `expirar` já avisa.
          auth.expirar();
          return throwError(() => erro);
        }),
        switchMap(() => next(comToken(req))),
      );
    }),
  );
};
