import { Routes } from '@angular/router';

const emConstrucao = () =>
  import('@shared/components/em-construcao').then((m) => m.EmConstrucaoComponent);

/** Montadas em `/leitura` (perfil mínimo Operador na rota pai). */
export const LEITURA_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'lotes' },
  {
    path: 'lotes',
    data: { titulo: 'Lotes e fila OMR', trilha: 'Correção · Lotes' },
    loadComponent: emConstrucao,
  },
  {
    path: 'revisao',
    data: { titulo: 'Revisão', trilha: 'Correção · Revisão' },
    loadComponent: emConstrucao,
  },
  {
    path: 'alertas',
    data: { titulo: 'Alertas', trilha: 'Correção · Alertas' },
    loadComponent: emConstrucao,
  },
];
