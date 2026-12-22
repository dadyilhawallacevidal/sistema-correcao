import { Routes } from '@angular/router';
import { perfilMinimoGuard } from '@core/guards/auth.guards';

const detalhe = () =>
  import('./pages/simulado-detalhe/simulado-detalhe.component').then(
    (m) => m.SimuladoDetalheComponent,
  );

/** Montadas em `/avaliacoes`. Consulta é de Leitor; escrita de simulado é de AdminCliente. */
export const AVALIACOES_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'simulados' },
  {
    path: 'simulados',
    data: { titulo: 'Simulados', trilha: 'Avaliação · Simulados' },
    loadComponent: () =>
      import('./pages/simulados/simulados.component').then((m) => m.SimuladosComponent),
  },
  {
    path: 'simulados/novo',
    canActivate: [perfilMinimoGuard('AdminCliente')],
    data: { titulo: 'Novo simulado', trilha: 'Avaliação · Simulados' },
    loadComponent: () =>
      import('./pages/simulado-novo/simulado-novo.component').then((m) => m.SimuladoNovoComponent),
  },
  { path: 'simulados/:id', pathMatch: 'full', redirectTo: 'simulados/:id/situacao' },
  {
    path: 'simulados/:id/editar',
    canActivate: [perfilMinimoGuard('AdminCliente')],
    data: { titulo: 'Editar simulado', trilha: 'Avaliação · Simulados' },
    loadComponent: () =>
      import('./pages/simulado-editar/simulado-editar.component').then(
        (m) => m.SimuladoEditarComponent,
      ),
  },
  {
    path: 'simulados/:id/:aba',
    data: { titulo: 'Simulado', trilha: 'Avaliação · Simulados' },
    loadComponent: detalhe,
  },
];
