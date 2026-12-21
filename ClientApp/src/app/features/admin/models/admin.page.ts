import { Aba } from '@shared/components/abas';

export const ABAS_EMPRESAS: Aba[] = [
  { rotulo: 'Empresas', rota: '/admin/empresas' },
  { rotulo: 'Clientes', rota: '/admin/clientes' },
];

export const PILL_SITUACAO = (ativo: boolean) => (ativo ? 'pill-success' : 'pill-neutral');
export const TEXTO_SITUACAO = (ativo: boolean) => (ativo ? 'Ativo' : 'Inativo');
