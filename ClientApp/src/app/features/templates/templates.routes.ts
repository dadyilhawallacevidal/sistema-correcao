import { Routes } from '@angular/router';

const emConstrucao = () =>
  import('@shared/components/em-construcao').then((m) => m.EmConstrucaoComponent);

/** Montadas em `/templates` (perfil mínimo Operador na rota pai; escrita é de AdminEmpresa). */
export const TEMPLATES_ROUTES: Routes = [
  {
    path: '',
    data: { titulo: 'Templates de cartão', trilha: 'Avaliação · Templates' },
    loadComponent: emConstrucao,
  },
];
