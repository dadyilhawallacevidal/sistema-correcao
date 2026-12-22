import { Routes } from '@angular/router';
import { perfilMinimoGuard } from '@core/guards/auth.guards';

const formulario = () =>
  import('./pages/template-form/template-form.component').then((m) => m.TemplateFormComponent);
/* Templates do próprio cliente: AdminCliente gerencia (contrato 8.2, item 5). */
const escrita = () => perfilMinimoGuard('AdminCliente');

/** Montadas em `/templates` (perfil mínimo Operador na rota pai). */
export const TEMPLATES_ROUTES: Routes = [
  {
    path: '',
    data: { titulo: 'Templates de cartão', trilha: 'Avaliação · Templates' },
    loadComponent: () =>
      import('./pages/templates/templates.component').then((m) => m.TemplatesComponent),
  },
  {
    path: 'novo',
    canActivate: [escrita()],
    data: { titulo: 'Novo template', trilha: 'Avaliação · Templates' },
    loadComponent: formulario,
  },
  {
    path: ':id',
    data: { titulo: 'Template de cartão', trilha: 'Avaliação · Templates' },
    loadComponent: () =>
      import('./pages/template-detalhe/template-detalhe.component').then(
        (m) => m.TemplateDetalheComponent,
      ),
  },
  {
    path: ':id/editar',
    canActivate: [escrita()],
    data: { titulo: 'Editar template', trilha: 'Avaliação · Templates' },
    loadComponent: formulario,
  },
];
