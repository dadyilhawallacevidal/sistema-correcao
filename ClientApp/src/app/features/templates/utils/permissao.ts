import { Signal, computed, inject } from '@angular/core';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';

/**
 * Escrita em templates do cliente: AdminCliente ou acima, sem escopo de unidade
 * (contrato 8.2, item 5). Só esconde botões: quem decide é o servidor.
 */
export function usarPodeEditar(): Signal<boolean> {
  const auth = inject(AuthService);
  return computed(() => temPerfilMinimo(auth.perfil(), 'AdminCliente') && !auth.restritoAUnidade());
}
