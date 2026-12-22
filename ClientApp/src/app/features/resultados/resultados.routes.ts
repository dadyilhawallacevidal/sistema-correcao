import { Routes } from '@angular/router';

/** Montadas em `/resultados` (Leitor). */
export const RESULTADOS_ROUTES: Routes = [
  {
    path: '',
    data: { titulo: 'Resultados', trilha: 'Análise · Resultados' },
    loadComponent: () =>
      import('./pages/resultados/resultados.component').then((m) => m.ResultadosComponent),
  },
  {
    path: ':simuladoId/alunos/:alunoId',
    data: { titulo: 'Resultado do aluno', trilha: 'Análise · Resultados' },
    loadComponent: () =>
      import('./pages/resultado-aluno/resultado-aluno.component').then(
        (m) => m.ResultadoAlunoComponent,
      ),
  },
];
