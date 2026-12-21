import { Tema } from '@shared/models/tema.model';
import { Perfil } from './perfil.model';

export interface LoginRequest {
  email: string;
  senha: string;
  dominio: string;
  manterConectado: boolean;
}

export interface TrocarSenhaRequest {
  senhaAtual: string;
  novaSenha: string;
}

export interface Referencia {
  id: string;
  nome: string;
}

export interface Marca extends Referencia {
  logoUrl: string | null;
}

export interface AuthResponse {
  accessToken: string;
  tokenType: 'Bearer';
  expiraEm: string;
  refreshToken: string;
  refreshExpiraEm: string;
  trocaSenhaObrigatoria: boolean;
  requerSelecaoCliente: boolean;
  usuario: { id: string; nome: string; perfil: Perfil };
  clienteAtivo: Referencia | null;
}

export interface ClienteDisponivel extends Marca {
  slug: string;
  unidadeId: string | null;
}

export interface MeResponse {
  usuario: {
    id: string;
    nome: string;
    email: string;
    perfil: Perfil;
    trocaSenhaObrigatoria: boolean;
  };
  empresa: Marca | null;
  clienteAtivo: Marca | null;
  unidadeAtiva: Referencia | null;
  tema: Tema | null;
  clientesDisponiveis: ClienteDisponivel[];
}

export interface Identidade {
  empresa: Marca;
  cliente: Marca | null;
  tema: Tema;
}
