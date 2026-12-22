import { Perfil } from '@core/models/perfil.model';
import { Tema } from '@shared/models/tema.model';

export interface Auditavel {
  id: string;
  ativo: boolean;
  criadoEm: string;
  atualizadoEm: string;
}

export interface Empresa extends Auditavel {
  nome: string;
  slug: string;
  dominio: string | null;
  emailRemetente: string | null;
  tema: Tema | null;
  logoUrl: string | null;
  quantidadeClientes: number;
}

export interface EmpresaPayload {
  nome: string;
  slug?: string;
  dominio: string | null;
  emailRemetente: string | null;
  tema: Tema | null;
  ativo?: boolean;
  administrador?: { nome: string; email: string };
}

export interface EmpresaCriada extends Empresa {
  administrador: { id: string; email: string; senhaTemporaria: string };
}

export interface TemaParcial {
  corPrimaria: string | null;
  corSecundaria: string | null;
}

export interface Cliente extends Auditavel {
  empresaId: string;
  nome: string;
  slug: string;
  dominio: string | null;
  tema: TemaParcial | null;
  temaEfetivo: Tema;
  logoUrl: string | null;
}

export interface ClientePayload {
  empresaId: string;
  nome: string;
  slug: string;
  dominio: string | null;
  tema: TemaParcial;
  ativo: boolean;
}

export interface Unidade extends Auditavel {
  /** Sequencial por cliente; vai no QR (contrato do piloto, seção 1). */
  codigo: number;
  nome: string;
  codigoInep: string | null;
  distrito: string | null;
}

export interface UnidadePayload {
  nome: string;
  codigoInep: string | null;
  distrito: string | null;
  ativo: boolean;
}

export interface Vinculo {
  id: string;
  clienteId: string;
  clienteNome: string;
  unidadeId: string | null;
  unidadeNome?: string | null;
  criadoEm: string;
}

export interface Usuario extends Auditavel {
  empresaId: string | null;
  nome: string;
  email: string;
  perfil: Perfil;
  trocaSenhaObrigatoria: boolean;
  ultimoAcessoEm: string | null;
  quantidadeVinculos?: number;
  vinculos?: Vinculo[];
}

export interface UsuarioPayload {
  nome: string;
  email: string;
  perfil: Perfil;
  ativo?: boolean;
  empresaId?: string;
  vinculos?: { clienteId: string; unidadeId: string | null }[];
}

export interface UsuarioCriado extends Usuario {
  senhaTemporaria: string;
}

export interface PerfilCatalogo {
  codigo: Perfil;
  nome: string;
  nivel: 'Plataforma' | 'Empresa' | 'Cliente';
  ordem: number;
}
