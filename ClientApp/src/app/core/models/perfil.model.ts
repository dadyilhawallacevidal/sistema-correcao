export type Perfil = 'AdminGeral' | 'AdminEmpresa' | 'AdminCliente' | 'Operador' | 'Leitor';

/** Contrato 2.1: quem tem ordem maior inclui o menor. */
export const ORDEM_PERFIL: Record<Perfil, number> = {
  AdminGeral: 4,
  AdminEmpresa: 3,
  AdminCliente: 2,
  Operador: 1,
  Leitor: 0,
};

export const NOME_PERFIL: Record<Perfil, string> = {
  AdminGeral: 'Administrador da plataforma',
  AdminEmpresa: 'Administrador da empresa',
  AdminCliente: 'Administrador do cliente',
  Operador: 'Operador',
  Leitor: 'Leitor',
};

export const AVISO_RESTRITO_A_UNIDADE = 'Seu acesso é restrito a uma unidade: aqui é só leitura.';

export function temPerfilMinimo(perfil: Perfil | undefined, minimo: Perfil): boolean {
  return perfil !== undefined && ORDEM_PERFIL[perfil] >= ORDEM_PERFIL[minimo];
}

/** Só AdminCliente, Operador e Leitor têm vínculos (contrato 3.5). */
export function aceitaVinculos(perfil: Perfil): boolean {
  return ORDEM_PERFIL[perfil] <= ORDEM_PERFIL.AdminCliente;
}
