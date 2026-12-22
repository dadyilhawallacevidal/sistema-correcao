import { Routes } from '@angular/router';
import { perfilMinimoGuard } from '@core/guards/auth.guards';

const emConstrucao = () =>
  import('@shared/components/em-construcao').then((m) => m.EmConstrucaoComponent);

/** Montadas em `/cadastros` (cliente ativo já exigido pela rota pai). */
export const CADASTROS_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'alunos' },
  {
    path: 'alunos',
    data: { titulo: 'Alunos', trilha: 'Cadastros · Alunos' },
    loadComponent: emConstrucao,
  },
  {
    path: 'turmas',
    data: { titulo: 'Turmas', trilha: 'Cadastros · Turmas' },
    loadComponent: emConstrucao,
  },
  {
    path: 'importacao',
    canActivate: [perfilMinimoGuard('Operador')],
    data: { titulo: 'Importar alunos', trilha: 'Cadastros · Importar alunos' },
    loadComponent: emConstrucao,
  },
];
