import { Routes } from '@angular/router';

const lotes = { titulo: 'Lotes e fila OMR', trilha: 'Correção · Lotes' };
const revisao = { titulo: 'Revisão', trilha: 'Correção · Revisão' };
const cartao = () => import('./pages/cartao/cartao.component').then((m) => m.CartaoComponent);

/** Montadas em `/leitura` (perfil mínimo Operador na rota pai). */
export const LEITURA_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'lotes' },
  {
    path: 'lotes',
    data: lotes,
    loadComponent: () => import('./pages/lotes/lotes.component').then((m) => m.LotesComponent),
  },
  {
    path: 'lotes/novo',
    data: { ...lotes, titulo: 'Novo lote' },
    loadComponent: () =>
      import('./pages/lote-novo/lote-novo.component').then((m) => m.LoteNovoComponent),
  },
  {
    path: 'lotes/:id',
    data: { ...lotes, titulo: 'Lote' },
    loadComponent: () =>
      import('./pages/lote-detalhe/lote-detalhe.component').then((m) => m.LoteDetalheComponent),
  },
  {
    path: 'revisao',
    data: revisao,
    loadComponent: () => import('./pages/fila/fila.component').then((m) => m.FilaComponent),
  },
  { path: 'revisao/:id', data: { ...revisao, titulo: 'Revisão do cartão' }, loadComponent: cartao },
  {
    path: 'alertas',
    data: { titulo: 'Alertas', trilha: 'Correção · Alertas' },
    loadComponent: () => import('./pages/alertas/alertas.component').then((m) => m.AlertasComponent),
  },
];
