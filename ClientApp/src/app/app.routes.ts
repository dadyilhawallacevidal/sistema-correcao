import { Routes } from '@angular/router';
import {
  anonimoGuard,
  autenticadoGuard,
  perfilMinimoGuard,
  senhaDefinitivaGuard,
  sessaoProntaGuard,
} from '@core/guards/auth.guards';

const empresas = () => perfilMinimoGuard('AdminEmpresa');
const usuarios = () => perfilMinimoGuard('AdminCliente');

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [anonimoGuard],
    loadComponent: () => import('@features/auth/pages/login/login.component').then((m) => m.LoginComponent),
  },
  {
    path: 'trocar-senha',
    canActivate: [autenticadoGuard],
    loadComponent: () =>
      import('@features/auth/pages/trocar-senha/trocar-senha.component').then((m) => m.TrocarSenhaComponent),
  },
  {
    path: 'selecionar-cliente',
    canActivate: [autenticadoGuard, senhaDefinitivaGuard],
    loadComponent: () =>
      import('@features/auth/pages/selecionar-cliente/selecionar-cliente.component').then(
        (m) => m.SelecionarClienteComponent,
      ),
  },
  {
    path: '',
    canActivate: [autenticadoGuard, sessaoProntaGuard],
    canActivateChild: [sessaoProntaGuard],
    loadComponent: () => import('@core/layout/main-layout').then((m) => m.MainLayoutComponent),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        data: { titulo: 'Dashboard', trilha: 'Visão geral' },
        loadComponent: () =>
          import('@features/dashboard/pages/dashboard/dashboard.component').then((m) => m.DashboardComponent),
      },
      {
        path: 'admin/empresas',
        canActivate: [empresas()],
        data: { titulo: 'Empresas e clientes', trilha: 'Administração · Empresas' },
        loadComponent: () =>
          import('@features/admin/pages/empresas/empresas.component').then((m) => m.EmpresasComponent),
      },
      {
        path: 'admin/empresas/nova',
        canActivate: [perfilMinimoGuard('AdminGeral')],
        data: { titulo: 'Nova empresa', trilha: 'Administração · Empresas' },
        loadComponent: () =>
          import('@features/admin/pages/empresa-form/empresa-form.component').then((m) => m.EmpresaFormComponent),
      },
      {
        path: 'admin/empresas/:id',
        canActivate: [empresas()],
        data: { titulo: 'Empresa', trilha: 'Administração · Empresas' },
        loadComponent: () =>
          import('@features/admin/pages/empresa-form/empresa-form.component').then((m) => m.EmpresaFormComponent),
      },
      {
        path: 'admin/clientes',
        canActivate: [empresas()],
        data: { titulo: 'Empresas e clientes', trilha: 'Administração · Clientes' },
        loadComponent: () =>
          import('@features/admin/pages/clientes/clientes.component').then((m) => m.ClientesComponent),
      },
      {
        path: 'admin/clientes/novo',
        canActivate: [empresas()],
        data: { titulo: 'Novo cliente', trilha: 'Administração · Clientes' },
        loadComponent: () =>
          import('@features/admin/pages/cliente-form/cliente-form.component').then((m) => m.ClienteFormComponent),
      },
      {
        path: 'admin/clientes/:id',
        canActivate: [empresas()],
        data: { titulo: 'Cliente', trilha: 'Administração · Clientes' },
        loadComponent: () =>
          import('@features/admin/pages/cliente-form/cliente-form.component').then((m) => m.ClienteFormComponent),
      },
      {
        path: 'admin/unidades',
        data: { titulo: 'Unidades', trilha: 'Administração · Unidades' },
        loadComponent: () =>
          import('@features/admin/pages/unidades/unidades.component').then((m) => m.UnidadesComponent),
      },
      {
        path: 'admin/unidades/nova',
        canActivate: [perfilMinimoGuard('AdminCliente')],
        data: { titulo: 'Nova unidade', trilha: 'Administração · Unidades' },
        loadComponent: () =>
          import('@features/admin/pages/unidade-form/unidade-form.component').then((m) => m.UnidadeFormComponent),
      },
      {
        path: 'admin/unidades/:id',
        data: { titulo: 'Unidade', trilha: 'Administração · Unidades' },
        loadComponent: () =>
          import('@features/admin/pages/unidade-form/unidade-form.component').then((m) => m.UnidadeFormComponent),
      },
      {
        path: 'admin/usuarios',
        canActivate: [usuarios()],
        data: { titulo: 'Usuários e perfis', trilha: 'Administração · Usuários' },
        loadComponent: () =>
          import('@features/admin/pages/usuarios/usuarios.component').then((m) => m.UsuariosComponent),
      },
      {
        path: 'admin/usuarios/novo',
        canActivate: [usuarios()],
        data: { titulo: 'Novo usuário', trilha: 'Administração · Usuários' },
        loadComponent: () =>
          import('@features/admin/pages/usuario-form/usuario-form.component').then((m) => m.UsuarioFormComponent),
      },
      {
        path: 'admin/usuarios/:id',
        canActivate: [usuarios()],
        data: { titulo: 'Usuário', trilha: 'Administração · Usuários' },
        loadComponent: () =>
          import('@features/admin/pages/usuario-form/usuario-form.component').then((m) => m.UsuarioFormComponent),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
