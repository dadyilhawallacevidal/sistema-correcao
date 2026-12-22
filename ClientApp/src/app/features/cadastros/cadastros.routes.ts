import { Routes } from '@angular/router';
import { perfilMinimoGuard } from '@core/guards/auth.guards';

const alunoForm = () =>
  import('./pages/aluno-form/aluno-form.component').then((m) => m.AlunoFormComponent);
const turmaForm = () =>
  import('./pages/turma-form/turma-form.component').then((m) => m.TurmaFormComponent);

/** Montadas em `/cadastros` (cliente ativo já exigido pela rota pai). */
export const CADASTROS_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'alunos' },
  {
    path: 'alunos',
    data: { titulo: 'Alunos', trilha: 'Cadastros · Alunos' },
    loadComponent: () => import('./pages/alunos/alunos.component').then((m) => m.AlunosComponent),
  },
  {
    path: 'alunos/novo',
    canActivate: [perfilMinimoGuard('Operador')],
    data: { titulo: 'Novo aluno', trilha: 'Cadastros · Alunos' },
    loadComponent: alunoForm,
  },
  {
    path: 'alunos/:id',
    data: { titulo: 'Aluno', trilha: 'Cadastros · Alunos' },
    loadComponent: () =>
      import('./pages/aluno-detalhe/aluno-detalhe.component').then((m) => m.AlunoDetalheComponent),
  },
  {
    path: 'alunos/:id/editar',
    canActivate: [perfilMinimoGuard('Operador')],
    data: { titulo: 'Editar aluno', trilha: 'Cadastros · Alunos' },
    loadComponent: alunoForm,
  },
  {
    path: 'turmas',
    data: { titulo: 'Turmas', trilha: 'Cadastros · Turmas' },
    loadComponent: () => import('./pages/turmas/turmas.component').then((m) => m.TurmasComponent),
  },
  {
    path: 'turmas/nova',
    canActivate: [perfilMinimoGuard('Operador')],
    data: { titulo: 'Nova turma', trilha: 'Cadastros · Turmas' },
    loadComponent: turmaForm,
  },
  {
    path: 'turmas/:id',
    data: { titulo: 'Turma', trilha: 'Cadastros · Turmas' },
    loadComponent: turmaForm,
  },
  {
    path: 'importacao',
    canActivate: [perfilMinimoGuard('Operador')],
    data: { titulo: 'Importar alunos', trilha: 'Cadastros · Importar alunos' },
    loadComponent: () =>
      import('./pages/importacao/importacao.component').then((m) => m.ImportacaoComponent),
  },
];
