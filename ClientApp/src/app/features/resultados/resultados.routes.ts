import { Routes } from '@angular/router';

const emConstrucao = () =>
  import('@shared/components/em-construcao').then((m) => m.EmConstrucaoComponent);

/** Montadas em `/resultados` (Leitor). */
export const RESULTADOS_ROUTES: Routes = [
  {
    path: '',
    data: { titulo: 'Resultados', trilha: 'Análise · Resultados' },
    loadComponent: emConstrucao,
  },
];
