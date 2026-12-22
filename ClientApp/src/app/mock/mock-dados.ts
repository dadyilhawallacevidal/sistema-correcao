/* Massa fictícia do modo mock. Nenhum dado real. */
import { Perfil } from '@core/models/perfil.model';
import { Cliente, Empresa, Unidade, Usuario } from '@features/admin/models/admin.model';

export const SENHA_MOCK = 'Senha-Forte-2026';

export type EmpresaMock = Omit<Empresa, 'quantidadeClientes'>;
export type ClienteMock = Omit<Cliente, 'temaEfetivo'>;
export type UnidadeMock = Unidade & { clienteId: string };

export interface VinculoMock {
  id: string;
  clienteId: string;
  unidadeId: string | null;
  criadoEm: string;
}

export type UsuarioMock = Omit<Usuario, 'vinculos' | 'quantidadeVinculos'> & {
  senha: string;
  vinculos: VinculoMock[];
};

export interface RefreshMock {
  usuarioId: string;
  sessaoId: string;
  clienteId: string | null;
  manterConectado: boolean;
  revogado: boolean;
}

export interface BancoMock {
  empresas: EmpresaMock[];
  clientes: ClienteMock[];
  unidades: UnidadeMock[];
  usuarios: UsuarioMock[];
  refresh: Record<string, RefreshMock>;
  tentativas: Record<string, number>;
  /** Uma fatia por módulo do piloto (`mock/piloto/`), semeada no primeiro uso. */
  piloto: Record<string, unknown>;
}

const DATA = '2026-12-02T10:00:00Z';
export const id = (n: number) => `0193f5a0-0000-7000-a000-${String(n).padStart(12, '0')}`;

export const IDS = {
  inove: id(1),
  educa: id(2),
  manaus: id(11),
  seducpa: id(12),
  boavista: id(13),
  meriti: id(14),
  saquarema: id(15),
  monteAlegre: id(100),
  plataforma: id(201),
  marina: id(202),
  gestor: id(203),
  pedro: id(204),
  leitor: id(205),
  novato: id(206),
  adminEduca: id(207),
};

export function criarBanco(): BancoMock {
  const base = { ativo: true, criadoEm: DATA, atualizadoEm: DATA };
  const empresas: EmpresaMock[] = [
    {
      ...base,
      id: IDS.inove,
      nome: 'Inove Ideias e Soluções',
      slug: 'inove',
      dominio: 'inoveideiasesolucoes.com.br',
      emailRemetente: 'nao-responder@inove.exemplo',
      tema: { corPrimaria: '#17275B', corSecundaria: '#FF8F2B' },
      logoUrl: null,
    },
    {
      ...base,
      id: IDS.educa,
      nome: 'Educa+ Avaliações',
      slug: 'educa-mais',
      dominio: 'educamais.app',
      emailRemetente: 'contato@educamais.exemplo',
      tema: { corPrimaria: '#0F4C3A', corSecundaria: '#F2B705' },
      logoUrl: null,
    },
  ];

  const cliente = (
    cid: string,
    empresaId: string,
    nome: string,
    slug: string,
    dominio: string,
    corPrimaria: string | null,
  ): ClienteMock => ({
    ...base,
    id: cid,
    empresaId,
    nome,
    slug,
    dominio,
    tema: { corPrimaria, corSecundaria: null },
    logoUrl: null,
  });
  const clientes = [
    cliente(IDS.manaus, IDS.inove, 'SEMED Manaus', 'semed-manaus', 'manaus.correcao.inove.app', null),
    cliente(IDS.seducpa, IDS.inove, 'SEDUC-PA', 'seduc-pa', 'seducpa.correcao.inove.app', '#5B1D3A'),
    cliente(IDS.boavista, IDS.inove, 'SME Boa Vista', 'sme-boa-vista', 'boavista.correcao.inove.app', '#2C3E50'),
    cliente(IDS.meriti, IDS.inove, 'SME São João de Meriti', 'sme-meriti', 'meriti.correcao.inove.app', '#0D6399'),
    cliente(IDS.saquarema, IDS.educa, 'SME Saquarema', 'sme-saquarema', 'saquarema.educamais.app', null),
  ];

  const nomes = ['Monte Alegre', 'Rio Negro', 'Parque 10', 'Castanheiras', 'Vila da Prata', 'Santa Luzia', 'São José'];
  const distritos = ['Distrito 1 · Sul', 'Distrito 2 · Norte', 'Distrito 3 · Leste'];
  const unidades: UnidadeMock[] = Array.from({ length: 28 }, (_, i) => ({
    ...base,
    id: id(100 + i),
    clienteId: IDS.manaus,
    codigo: i + 1,
    nome: `E.M. ${nomes[i % nomes.length]}${i < nomes.length ? '' : ` ${Math.floor(i / nomes.length) + 1}`}`,
    codigoInep: String(13045600 + i),
    distrito: distritos[i % distritos.length],
  }));
  unidades.push({
    ...base,
    id: id(150),
    clienteId: IDS.seducpa,
    codigo: 1,
    nome: 'E.E. Ver-o-Peso',
    codigoInep: '15000001',
    distrito: 'URE Belém',
  });

  const vinculo = (n: number, clienteId: string, unidadeId: string | null = null): VinculoMock => ({
    id: id(n),
    clienteId,
    unidadeId,
    criadoEm: DATA,
  });
  const usuario = (
    uid: string,
    empresaId: string | null,
    nome: string,
    email: string,
    perfil: Perfil,
    vinculos: VinculoMock[] = [],
    trocaSenhaObrigatoria = false,
  ): UsuarioMock => ({
    ...base,
    id: uid,
    empresaId,
    nome,
    email,
    perfil,
    trocaSenhaObrigatoria,
    ultimoAcessoEm: trocaSenhaObrigatoria ? null : '2026-12-20T10:47:00Z',
    senha: SENHA_MOCK,
    vinculos,
  });
  const usuarios = [
    usuario(IDS.plataforma, null, 'Admin Plataforma', 'admin@plataforma.exemplo', 'AdminGeral'),
    usuario(IDS.marina, IDS.inove, 'Marina Costa', 'marina.costa@exemplo.gov.br', 'AdminEmpresa'),
    usuario(IDS.gestor, IDS.inove, 'Carla Nogueira', 'gestor@manaus.exemplo', 'AdminCliente', [
      vinculo(301, IDS.manaus),
    ]),
    usuario(IDS.pedro, IDS.inove, 'Pedro Albuquerque', 'pedro.albuquerque@inove.exemplo', 'Operador', [
      vinculo(302, IDS.manaus),
      vinculo(303, IDS.seducpa),
    ]),
    usuario(IDS.leitor, IDS.inove, 'Tiago Lemos', 'leitor@manaus.exemplo', 'Leitor', [
      vinculo(304, IDS.manaus, IDS.monteAlegre),
    ]),
    usuario(IDS.novato, IDS.inove, 'Valéria Moraes', 'novo@manaus.exemplo', 'AdminCliente', [vinculo(305, IDS.manaus)], true),
    usuario(IDS.adminEduca, IDS.educa, 'Admin Educa', 'admin@educamais.exemplo', 'AdminEmpresa'),
    ...Array.from({ length: 24 }, (_, i) =>
      usuario(
        id(400 + i),
        IDS.inove,
        `Usuário Fictício ${String(i + 1).padStart(2, '0')}`,
        `usuario${i + 1}@manaus.exemplo`,
        i % 3 === 0 ? 'Operador' : 'Leitor',
        [vinculo(500 + i, IDS.manaus)],
      ),
    ),
  ];

  return { empresas, clientes, unidades, usuarios, refresh: {}, tentativas: {}, piloto: {} };
}
