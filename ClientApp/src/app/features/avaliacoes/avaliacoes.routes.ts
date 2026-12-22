import { Routes } from '@angular/router';

const emConstrucao = () =>
  import('@shared/components/em-construcao').then((m) => m.EmConstrucaoComponent);

/** Montadas em `/avaliacoes`. Consulta é de Leitor; proteja as telas de escrita. */
export const AVALIACOES_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'simulados' },
  {
    path: 'simulados',
    data: { titulo: 'Simulados', trilha: 'Avaliação · Simulados' },
    loadComponent: emConstrucao,
  },
];
