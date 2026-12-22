import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { ToastService } from '@shared/services/toast.service';
import { Perfil, temPerfilMinimo } from '../models/perfil.model';
import { AuthService } from '../services/auth.service';

/* Guards são conveniência de UX: a autorização de verdade é do servidor. */

export const autenticadoGuard: CanActivateFn = (_rota, estado) => {
  const auth = inject(AuthService);
  if (auth.autenticado()) return true;
  return inject(Router).createUrlTree(['/login'], { queryParams: { retorno: estado.url } });
};

export const anonimoGuard: CanActivateFn = () =>
  inject(AuthService).autenticado() ? inject(Router).createUrlTree(['/dashboard']) : true;

export const senhaDefinitivaGuard: CanActivateFn = () =>
  inject(AuthService).trocaPendente() ? inject(Router).createUrlTree(['/trocar-senha']) : true;

/** Área principal: exige senha definitiva e, quando obrigatório, cliente ativo. */
export const sessaoProntaGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (auth.trocaPendente()) return router.createUrlTree(['/trocar-senha']);
  if (auth.precisaSelecionarCliente()) return router.createUrlTree(['/selecionar-cliente']);
  return true;
};

/** Os módulos do piloto exigem cliente ativo, também para admin de empresa e plataforma. */
export const clienteAtivoGuard: CanActivateFn = () => {
  if (inject(AuthService).me()?.clienteAtivo) return true;
  inject(ToastService).info('Selecione um cliente para usar este módulo.');
  return inject(Router).createUrlTree(['/selecionar-cliente']);
};

export function perfilMinimoGuard(minimo: Perfil): CanActivateFn {
  return () => {
    if (temPerfilMinimo(inject(AuthService).perfil(), minimo)) return true;
    inject(ToastService).erro('Seu perfil não tem acesso a esta área.');
    return inject(Router).createUrlTree(['/dashboard']);
  };
}
