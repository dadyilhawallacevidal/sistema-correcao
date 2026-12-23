/*
 * Implementação em memória do contrato v1, só para desenvolver e testar o
 * frontend. Não substitui a suíte de isolamento do backend.
 */
import { AuthResponse, ClienteDisponivel, MeResponse } from '@core/models/auth.model';
import { NOME_PERFIL, ORDEM_PERFIL, Perfil, aceitaVinculos } from '@core/models/perfil.model';
import { PerfilCatalogo, TemaParcial } from '@features/admin/models/admin.model';
import { TEMA_PADRAO, Tema } from '@shared/models/tema.model';
import { semAcento } from '@shared/utils/texto';
import {
  BancoMock,
  ClienteMock,
  EmpresaMock,
  SENHA_MOCK,
  UnidadeMock,
  UsuarioMock,
  criarBanco,
} from './mock-dados';
import { MockErro, duplicado, invalido, naoEncontrado, negado } from './mock-erro';
import { MODULOS_PILOTO } from './piloto';
import { ArquivoEnviadoMock, ArquivoResposta, ModuloMock, PedidoPiloto } from './piloto/apoio-mock';

const CHAVE = 'sc.mock.v1';
const MINUTOS_ACESSO = 15;

export interface RespostaMock {
  status: number;
  body: unknown;
  headers?: Record<string, string>;
}

interface Claims {
  sub: string;
  perfil: Perfil;
  cliente_id: string | null;
  unidade_id: string | null;
  troca_senha: boolean;
  sid: string;
  exp: number;
}

export type ArquivoMock = ArquivoEnviadoMock;

interface Pedido {
  metodo: string;
  params: URLSearchParams;
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  corpo: any;
  token: string | null;
  ids: string[];
}

type Ator = Claims & { usuario: UsuarioMock };
type Rota = [string, RegExp, (p: Pedido) => unknown, number?];

const agora = () => new Date().toISOString().replace(/\.\d+Z$/, 'Z');
const novoId = () => crypto.randomUUID();

export class MockApi {
  private banco: BancoMock;

  constructor(private readonly armazenamento: Storage | null = null) {
    const salvo = armazenamento?.getItem(CHAVE);
    this.banco = salvo ? (JSON.parse(salvo) as BancoMock) : criarBanco();
  }

  reiniciar(): void {
    this.banco = criarBanco();
    this.armazenamento?.removeItem(CHAVE);
  }

  /** `caminho` sem o prefixo `/api/v1`. */
  responder(metodo: string, caminho: string, params: URLSearchParams, corpo: unknown, token: string | null): RespostaMock {
    for (const [verbo, padrao, acao, status] of this.rotas) {
      const achado = verbo === metodo ? padrao.exec(caminho) : null;
      if (!achado) continue;
      const body = acao({ metodo, params, corpo, token, ids: achado.slice(1) });
      this.persistir();
      return { status: status ?? (body === undefined ? 204 : 200), body: body ?? null };
    }
    const piloto = this.responderPiloto({ metodo, params, corpo, token, ids: [] }, caminho);
    if (piloto) return piloto;
    throw naoEncontrado();
  }

  private responderPiloto(p: Pedido, caminho: string): RespostaMock | null {
    for (const modulo of MODULOS_PILOTO) {
      for (const rota of modulo.rotas) {
        const achado = rota.metodo === p.metodo ? rota.padrao.exec(caminho) : null;
        if (!achado) continue;
        const ator = this.exigir(p, rota.perfil);
        const clienteId = this.tenant(ator);
        const contexto = <E>(alvo: ModuloMock<E>): PedidoPiloto<E> => ({
          params: p.params,
          corpo: p.corpo,
          ids: achado.slice(1),
          ator: {
            usuarioId: ator.sub,
            nome: ator.usuario.nome,
            perfil: ator.perfil,
            clienteId,
            unidadeId: ator.unidade_id,
          },
          estado: this.fatia(alvo),
          estadoDe: (outro) => this.fatia(outro),
          unidades: () => this.unidadesVisiveis(p).map((u) => this.publicarUnidade(u)),
          logos: () => {
            const cliente = this.banco.clientes.find((c) => c.id === clienteId);
            const empresa = this.banco.empresas.find((e) => e.id === cliente?.empresaId);
            return { cliente: cliente?.logoUrl ?? null, empresa: empresa?.logoUrl ?? null };
          },
          jobTerminado: (job) => {
            for (const ouvinte of MODULOS_PILOTO) {
              ouvinte.aoTerminarJob?.[job.tipo]?.(job, contexto(ouvinte));
            }
          },
        });
        const body = rota.acao(contexto(modulo));
        this.persistir();
        const status = rota.status ?? (body === undefined ? 204 : 200);
        if (!(body instanceof ArquivoResposta)) return { status, body: body ?? null };
        const disposicao = body.nome ? { 'Content-Disposition': `attachment; filename="${body.nome}"` } : null;
        return { status, body, headers: { 'Content-Type': body.tipo, ...disposicao } };
      }
    }
    return null;
  }

  private fatia<E>(modulo: ModuloMock<E>): E {
    // Banco salvo antes do piloto não tem a chave.
    this.banco.piloto ??= {};
    return (this.banco.piloto[modulo.nome] ??= modulo.semear()) as E;
  }

  private persistir(): void {
    try {
      this.armazenamento?.setItem(CHAVE, JSON.stringify(this.banco));
    } catch {
      // Cota do navegador (upload grande): os dados seguem só em memória.
    }
  }

  private readonly rotas: Rota[] = [
    ['GET', /^\/publico\/identidade$/, (p) => this.identidade(p.params.get('dominio') ?? '')],
    ['POST', /^\/auth\/login$/, (p) => this.login(p.corpo)],
    ['POST', /^\/auth\/refresh$/, (p) => this.refresh(p.corpo?.refreshToken)],
    ['POST', /^\/auth\/logout$/, (p) => this.logout(p)],
    ['POST', /^\/auth\/trocar-cliente$/, (p) => this.trocarCliente(p)],
    ['GET', /^\/auth\/me$/, (p) => this.me(this.ator(p, true))],
    ['POST', /^\/auth\/trocar-senha$/, (p) => this.trocarSenha(p)],

    ['GET', /^\/empresas$/, (p) => this.listarEmpresas(p)],
    ['POST', /^\/empresas$/, (p) => this.criarEmpresa(p), 201],
    ['GET', /^\/empresas\/([^/]+)$/, (p) => this.verEmpresa(this.empresaDoAtor(p))],
    ['PUT', /^\/empresas\/([^/]+)$/, (p) => this.atualizarEmpresa(p)],
    ['DELETE', /^\/empresas\/([^/]+)$/, (p) => this.desativarEmpresa(p)],
    ['PUT', /^\/empresas\/([^/]+)\/logo$/, (p) => this.logo(this.empresaDoAtor(p), p.corpo)],
    ['DELETE', /^\/empresas\/([^/]+)\/logo$/, (p) => this.logo(this.empresaDoAtor(p), null)],

    ['GET', /^\/clientes$/, (p) => this.listarClientes(p)],
    ['POST', /^\/clientes$/, (p) => this.criarCliente(p), 201],
    ['GET', /^\/clientes\/([^/]+)$/, (p) => this.verCliente(this.clienteDoAtor(p, 'AdminCliente'))],
    ['PUT', /^\/clientes\/([^/]+)$/, (p) => this.atualizarCliente(p)],
    ['DELETE', /^\/clientes\/([^/]+)$/, (p) => this.desativar(this.clienteDoAtor(p, 'AdminEmpresa'))],
    ['PUT', /^\/clientes\/([^/]+)\/logo$/, (p) => this.logo(this.clienteDoAtor(p, 'AdminEmpresa'), p.corpo)],
    ['DELETE', /^\/clientes\/([^/]+)\/logo$/, (p) => this.logo(this.clienteDoAtor(p, 'AdminEmpresa'), null)],

    ['GET', /^\/unidades\/distritos$/, (p) => this.distritos(p)],
    ['GET', /^\/unidades$/, (p) => this.listarUnidades(p)],
    ['POST', /^\/unidades$/, (p) => this.gravarUnidade(p), 201],
    ['GET', /^\/unidades\/([^/]+)$/, (p) => this.publicarUnidade(this.unidadeDoAtor(p))],
    ['PUT', /^\/unidades\/([^/]+)$/, (p) => this.gravarUnidade(p)],
    ['DELETE', /^\/unidades\/([^/]+)$/, (p) => this.desativarUnidade(p)],

    ['GET', /^\/usuarios$/, (p) => this.listarUsuarios(p)],
    ['POST', /^\/usuarios$/, (p) => this.criarUsuario(p), 201],
    ['GET', /^\/usuarios\/([^/]+)$/, (p) => this.verUsuario(this.usuarioDoAtor(p))],
    ['PUT', /^\/usuarios\/([^/]+)$/, (p) => this.atualizarUsuario(p)],
    ['DELETE', /^\/usuarios\/([^/]+)$/, (p) => this.desativarUsuario(p)],
    ['POST', /^\/usuarios\/([^/]+)\/redefinir-senha$/, (p) => this.redefinirSenha(p)],
    ['GET', /^\/usuarios\/([^/]+)\/vinculos$/, (p) => this.vinculos(this.ator(p), this.usuarioDoAtor(p))],
    ['PUT', /^\/usuarios\/([^/]+)\/vinculos\/([^/]+)$/, (p) => this.vincular(p)],
    ['DELETE', /^\/usuarios\/([^/]+)\/vinculos\/([^/]+)$/, (p) => this.desvincular(p)],
    ['GET', /^\/perfis$/, (p) => this.perfis(this.ator(p))],
  ];

  /* ---------- identidade e sessão ---------- */

  private identidade(dominio: string) {
    // Como a API: a identidade responde mesmo para empresa ou cliente inativo.
    const cliente = this.banco.clientes.find((c) => c.dominio === dominio);
    const empresa = this.banco.empresas.find((e) =>
      cliente ? e.id === cliente.empresaId : e.dominio === dominio,
    );
    if (!empresa) throw new MockErro(404, 'dominio-desconhecido', 'Domínio desconhecido.');
    return {
      empresa: this.marca(empresa),
      cliente: cliente ? this.marca(cliente) : null,
      tema: this.temaEfetivo(empresa, cliente?.tema),
    };
  }

  private login(c: { email: string; senha: string; dominio: string; manterConectado: boolean }): AuthResponse {
    const email = (c.email ?? '').trim().toLowerCase();
    if ((this.banco.tentativas[email] ?? 0) >= 5) {
      throw new MockErro(429, 'muitas-tentativas', 'Muitas tentativas. Aguarde.', undefined, { 'Retry-After': '900' });
    }
    const credenciais = () => new MockErro(401, 'credenciais-invalidas', 'E-mail ou senha inválidos.');
    const usuario = this.banco.usuarios.find((u) => u.email === email);
    if (!usuario || usuario.senha !== c.senha) {
      this.banco.tentativas[email] = (this.banco.tentativas[email] ?? 0) + 1;
      this.armazenamento?.setItem(CHAVE, JSON.stringify(this.banco));
      throw credenciais();
    }
    delete this.banco.tentativas[email];
    if (!usuario.ativo) throw new MockErro(403, 'usuario-inativo', 'Usuário desativado.');
    const empresa = this.banco.empresas.find((e) => e.id === usuario.empresaId);
    if (usuario.perfil !== 'AdminGeral' && !empresa?.ativo) {
      throw new MockErro(403, 'empresa-inativa', 'Empresa desativada.');
    }
    const disponiveis = this.clientesDe(usuario);
    const doDominio = this.banco.clientes.find((x) => x.dominio === c.dominio);
    if (usuario.perfil !== 'AdminGeral') {
      const daEmpresa = empresa?.dominio === c.dominio || doDominio?.empresaId === usuario.empresaId;
      if (!daEmpresa) throw credenciais();
    }
    const fixo = disponiveis.find((d) => d.id === doDominio?.id);
    const ativo = fixo ?? (disponiveis.length === 1 ? disponiveis[0] : undefined);
    usuario.ultimoAcessoEm = agora();
    return this.emitir(usuario, ativo?.id ?? null, novoId(), c.manterConectado);
  }

  private emitir(u: UsuarioMock, clienteId: string | null, sessaoId: string, manterConectado: boolean): AuthResponse {
    const vinculo = u.vinculos.find((v) => v.clienteId === clienteId);
    const claims: Claims = {
      sub: u.id,
      perfil: u.perfil,
      cliente_id: clienteId,
      unidade_id: vinculo?.unidadeId ?? null,
      troca_senha: u.trocaSenhaObrigatoria,
      sid: sessaoId,
      exp: Math.floor(Date.now() / 1000) + MINUTOS_ACESSO * 60,
    };
    const refreshToken = `r1_${novoId()}`;
    this.banco.refresh[refreshToken] = { usuarioId: u.id, sessaoId, clienteId, manterConectado, revogado: false };
    const cliente = this.banco.clientes.find((c) => c.id === clienteId);
    const horas = manterConectado ? 24 * 7 : 12;
    return {
      accessToken: `mock.${btoa(JSON.stringify(claims))}`,
      tokenType: 'Bearer',
      expiraEm: new Date(claims.exp * 1000).toISOString(),
      refreshToken,
      refreshExpiraEm: new Date(Date.now() + horas * 3_600_000).toISOString(),
      trocaSenhaObrigatoria: u.trocaSenhaObrigatoria,
      requerSelecaoCliente: !clienteId && this.clientesDe(u).length > 1,
      usuario: { id: u.id, nome: u.nome, perfil: u.perfil },
      clienteAtivo: cliente ? { id: cliente.id, nome: cliente.nome } : null,
    };
  }

  private refresh(token: string): AuthResponse {
    const invalida = () => new MockErro(401, 'refresh-invalido', 'Sessão expirada.');
    const registro = this.banco.refresh[token];
    if (!registro) throw invalida();
    if (registro.revogado) {
      this.revogar((r) => r.sessaoId === registro.sessaoId);
      this.armazenamento?.setItem(CHAVE, JSON.stringify(this.banco));
      throw invalida();
    }
    registro.revogado = true;
    const usuario = this.banco.usuarios.find((u) => u.id === registro.usuarioId);
    if (!usuario?.ativo) throw invalida();
    if (registro.clienteId && !this.clientesDe(usuario).some((c) => c.id === registro.clienteId)) throw invalida();
    return this.emitir(usuario, registro.clienteId, registro.sessaoId, registro.manterConectado);
  }

  private logout(p: Pedido): undefined {
    const sessaoId = this.banco.refresh[p.corpo?.refreshToken]?.sessaoId ?? this.ator(p, true).sid;
    this.revogar((r) => r.sessaoId === sessaoId);
  }

  private trocarCliente(p: Pedido): AuthResponse {
    const ator = this.ator(p);
    const clienteId = p.corpo?.clienteId as string;
    if (!this.clientesDe(ator.usuario).some((c) => c.id === clienteId)) {
      throw new MockErro(403, 'cliente-nao-permitido', 'Cliente não permitido.');
    }
    const manter = Object.values(this.banco.refresh).some((r) => r.sessaoId === ator.sid && r.manterConectado);
    this.revogar((r) => r.sessaoId === ator.sid);
    return this.emitir(ator.usuario, clienteId, ator.sid, manter);
  }

  private me(ator: Ator): MeResponse {
    const u = ator.usuario;
    const cliente = this.banco.clientes.find((c) => c.id === ator.cliente_id);
    const empresa = this.banco.empresas.find((e) => e.id === (cliente?.empresaId ?? u.empresaId));
    const unidade = this.banco.unidades.find((x) => x.id === ator.unidade_id);
    return {
      usuario: {
        id: u.id,
        nome: u.nome,
        email: u.email,
        perfil: u.perfil,
        trocaSenhaObrigatoria: u.trocaSenhaObrigatoria,
      },
      empresa: empresa ? this.marca(empresa) : null,
      clienteAtivo: cliente ? this.marca(cliente) : null,
      unidadeAtiva: unidade ? { id: unidade.id, nome: unidade.nome } : null,
      tema: empresa ? this.temaEfetivo(empresa, cliente?.tema) : TEMA_PADRAO,
      clientesDisponiveis: this.clientesDe(u),
    };
  }

  private trocarSenha(p: Pedido): AuthResponse {
    const ator = this.ator(p, true);
    const u = ator.usuario;
    const { senhaAtual, novaSenha } = p.corpo as { senhaAtual: string; novaSenha: string };
    if (senhaAtual !== u.senha) {
      throw new MockErro(401, 'credenciais-invalidas', 'Senha atual incorreta.');
    }
    const fraca = !/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{10,128}$/.test(novaSenha);
    if (fraca || novaSenha === u.senha || novaSenha === u.email) {
      throw invalido({ novaSenha: ['A senha não atende à política.'] });
    }
    u.senha = novaSenha;
    u.trocaSenhaObrigatoria = false;
    this.revogar((r) => r.usuarioId === u.id);
    return this.emitir(u, ator.cliente_id, ator.sid, false);
  }

  /* ---------- autorização ---------- */

  private ator(p: Pedido, permiteTroca = false): Ator {
    const naoAutenticado = () => new MockErro(401, 'nao-autenticado', 'Sessão não autenticada.');
    if (!p.token?.startsWith('mock.')) throw naoAutenticado();
    const claims = JSON.parse(atob(p.token.slice(5))) as Claims;
    const usuario = this.banco.usuarios.find((u) => u.id === claims.sub);
    if (!usuario || claims.exp * 1000 < Date.now()) throw naoAutenticado();
    if (claims.troca_senha && !permiteTroca) {
      throw new MockErro(403, 'troca-senha-obrigatoria', 'Troque a senha para continuar.');
    }
    return { ...claims, usuario };
  }

  private exigir(p: Pedido, minimo: Perfil): Ator {
    const ator = this.ator(p);
    if (ORDEM_PERFIL[ator.perfil] < ORDEM_PERFIL[minimo]) throw negado();
    return ator;
  }

  private empresaDoAtor(p: Pedido): EmpresaMock {
    const ator = this.exigir(p, 'AdminEmpresa');
    const empresa = this.banco.empresas.find((e) => e.id === p.ids[0]);
    if (!empresa || (ator.perfil !== 'AdminGeral' && empresa.id !== ator.usuario.empresaId)) throw naoEncontrado();
    return empresa;
  }

  private clienteDoAtor(p: Pedido, minimo: Perfil): ClienteMock {
    const ator = this.exigir(p, minimo);
    const cliente = this.banco.clientes.find((c) => c.id === p.ids[0]);
    const fora =
      !cliente ||
      (ator.perfil === 'AdminEmpresa' && cliente.empresaId !== ator.usuario.empresaId) ||
      (ator.perfil === 'AdminCliente' && cliente.id !== ator.cliente_id);
    if (!cliente || fora) throw naoEncontrado();
    return cliente;
  }

  private tenant(ator: Ator): string {
    if (!ator.cliente_id) {
      throw new MockErro(403, 'cliente-ativo-obrigatorio', 'Selecione um cliente.');
    }
    return ator.cliente_id;
  }

  private clientesDe(u: UsuarioMock): ClienteDisponivel[] {
    return this.banco.clientes
      .filter((c) => c.ativo && this.banco.empresas.some((e) => e.id === c.empresaId && e.ativo))
      .filter((c) => {
        if (u.perfil === 'AdminGeral') return true;
        if (u.perfil === 'AdminEmpresa') return c.empresaId === u.empresaId;
        return u.vinculos.some((v) => v.clienteId === c.id);
      })
      .map((c) => ({
        ...this.marca(c),
        slug: c.slug,
        unidadeId: u.vinculos.find((v) => v.clienteId === c.id)?.unidadeId ?? null,
      }))
      .sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'));
  }

  /* ---------- empresas ---------- */

  private verEmpresa(e: EmpresaMock) {
    // A API devolve o tema já resolvido, nunca nulo.
    return { ...e, tema: this.temaEfetivo(e), quantidadeClientes: this.banco.clientes.filter((c) => c.empresaId === e.id).length };
  }

  private listarEmpresas(p: Pedido) {
    const ator = this.exigir(p, 'AdminEmpresa');
    const itens = this.banco.empresas
      .filter((e) => ator.perfil === 'AdminGeral' || e.id === ator.usuario.empresaId)
      .map((e) => this.verEmpresa(e));
    return this.paginar(itens, p.params, (e) => [e.nome, e.slug, e.dominio]);
  }

  private criarEmpresa(p: Pedido) {
    this.exigir(p, 'AdminGeral');
    const c = p.corpo;
    this.validarMarca(c);
    const email = String(c.administrador?.email ?? '').toLowerCase();
    if (this.banco.empresas.some((e) => igual(e.nome, c.nome) || e.slug === c.slug)) throw duplicado('nome ou slug');
    this.dominioLivre(c.dominio);
    if (this.banco.usuarios.some((u) => u.email === email)) throw duplicado('e-mail');
    const empresa: EmpresaMock = {
      id: novoId(),
      nome: c.nome,
      slug: c.slug,
      dominio: c.dominio ?? null,
      emailRemetente: c.emailRemetente ?? null,
      tema: c.tema ?? null,
      logoUrl: null,
      ativo: true,
      criadoEm: agora(),
      atualizadoEm: agora(),
    };
    this.banco.empresas.push(empresa);
    const senhaTemporaria = senhaAleatoria();
    const admin = this.novoUsuario(empresa.id, c.administrador.nome, email, 'AdminEmpresa', senhaTemporaria);
    return { ...this.verEmpresa(empresa), administrador: { id: admin.id, email, senhaTemporaria } };
  }

  private atualizarEmpresa(p: Pedido) {
    const empresa = this.empresaDoAtor(p);
    const ator = this.ator(p);
    const c = p.corpo;
    if (ator.perfil !== 'AdminGeral' && c.ativo !== undefined && c.ativo !== empresa.ativo) throw negado();
    this.validarMarca({ ...c, slug: empresa.slug });
    if (this.banco.empresas.some((e) => e.id !== empresa.id && igual(e.nome, c.nome))) throw duplicado('nome');
    this.dominioLivre(c.dominio, empresa.id);
    Object.assign(empresa, {
      nome: c.nome,
      dominio: c.dominio ?? null,
      emailRemetente: c.emailRemetente ?? null,
      tema: c.tema ?? null,
      ativo: c.ativo ?? empresa.ativo,
      atualizadoEm: agora(),
    });
    return this.verEmpresa(empresa);
  }

  private desativarEmpresa(p: Pedido): undefined {
    this.exigir(p, 'AdminGeral');
    this.desativar(this.empresaDoAtor(p));
  }

  /* ---------- clientes ---------- */

  private verCliente(c: ClienteMock) {
    const empresa = this.banco.empresas.find((e) => e.id === c.empresaId)!;
    return { ...c, temaEfetivo: this.temaEfetivo(empresa, c.tema) };
  }

  private listarClientes(p: Pedido) {
    const ator = this.exigir(p, 'AdminEmpresa');
    const empresaId = ator.perfil === 'AdminGeral' ? p.params.get('empresaId') : ator.usuario.empresaId;
    const itens = this.banco.clientes
      .filter((c) => !empresaId || c.empresaId === empresaId)
      .map((c) => this.verCliente(c));
    return this.paginar(itens, p.params, (c) => [c.nome, c.slug, c.dominio]);
  }

  private criarCliente(p: Pedido) {
    const ator = this.exigir(p, 'AdminEmpresa');
    const c = p.corpo;
    if (ator.perfil !== 'AdminGeral' && c.empresaId !== ator.usuario.empresaId) throw negado();
    if (!this.banco.empresas.some((e) => e.id === c.empresaId)) throw naoEncontrado();
    this.validarMarca(c);
    const irmaos = this.banco.clientes.filter((x) => x.empresaId === c.empresaId);
    if (irmaos.some((x) => igual(x.nome, c.nome) || x.slug === c.slug)) throw duplicado('nome ou slug');
    this.dominioLivre(c.dominio);
    const cliente: ClienteMock = {
      id: novoId(),
      empresaId: c.empresaId,
      nome: c.nome,
      slug: c.slug,
      dominio: c.dominio ?? null,
      tema: c.tema ?? { corPrimaria: null, corSecundaria: null },
      logoUrl: null,
      ativo: c.ativo ?? true,
      criadoEm: agora(),
      atualizadoEm: agora(),
    };
    this.banco.clientes.push(cliente);
    return this.verCliente(cliente);
  }

  private atualizarCliente(p: Pedido) {
    const cliente = this.clienteDoAtor(p, 'AdminEmpresa');
    const c = p.corpo;
    if (c.empresaId !== cliente.empresaId) throw invalido({ empresaId: ['A empresa não pode ser alterada.'] });
    if (c.slug !== cliente.slug) throw invalido({ slug: ['O slug não pode ser alterado.'] });
    this.validarMarca(c);
    const irmaos = this.banco.clientes.filter((x) => x.empresaId === cliente.empresaId && x.id !== cliente.id);
    if (irmaos.some((x) => igual(x.nome, c.nome))) throw duplicado('nome');
    this.dominioLivre(c.dominio, cliente.id);
    Object.assign(cliente, {
      nome: c.nome,
      dominio: c.dominio ?? null,
      tema: c.tema ?? { corPrimaria: null, corSecundaria: null },
      ativo: c.ativo ?? true,
      atualizadoEm: agora(),
    });
    return this.verCliente(cliente);
  }

  private logo(alvo: EmpresaMock | ClienteMock, corpo: { arquivo: ArquivoMock } | null) {
    if (!corpo) {
      alvo.logoUrl = null;
      return undefined;
    }
    const { dataUrl, tipo, tamanho } = corpo.arquivo;
    if (!['image/png', 'image/jpeg', 'image/svg+xml'].includes(tipo)) {
      throw new MockErro(415, 'tipo-nao-suportado', 'Envie PNG, JPEG ou SVG.');
    }
    if (tamanho > 1_048_576) throw new MockErro(413, 'arquivo-grande', 'O arquivo passa de 1 MB.');
    alvo.logoUrl = dataUrl;
    return { logoUrl: dataUrl };
  }

  /* ---------- unidades ---------- */

  private unidadesVisiveis(p: Pedido): UnidadeMock[] {
    const ator = this.exigir(p, 'Leitor');
    const tenant = this.tenant(ator);
    return this.banco.unidades.filter(
      (u) => u.clienteId === tenant && (!ator.unidade_id || u.id === ator.unidade_id),
    );
  }

  private unidadeDoAtor(p: Pedido): UnidadeMock {
    const unidade = this.unidadesVisiveis(p).find((u) => u.id === p.ids[0]);
    if (!unidade) throw naoEncontrado();
    return unidade;
  }

  private publicarUnidade({ clienteId: _tenant, ...unidade }: UnidadeMock) {
    return unidade;
  }

  private listarUnidades(p: Pedido) {
    const distrito = p.params.get('distrito');
    const itens = this.unidadesVisiveis(p)
      .filter((u) => !distrito || u.distrito === distrito)
      .map((u) => this.publicarUnidade(u));
    return this.paginar(itens, p.params, (u) => [u.nome, u.codigoInep]);
  }

  private distritos(p: Pedido) {
    const valores = this.unidadesVisiveis(p)
      .map((u) => u.distrito)
      .filter((d): d is string => !!d);
    return [...new Set(valores)].sort((a, b) => a.localeCompare(b, 'pt-BR'));
  }

  private escritaDeUnidade(p: Pedido): string {
    const ator = this.exigir(p, 'AdminCliente');
    const tenant = this.tenant(ator);
    if (ator.unidade_id) throw negado();
    return tenant;
  }

  private gravarUnidade(p: Pedido) {
    const tenant = this.escritaDeUnidade(p);
    const atual = p.ids[0] ? this.unidadeDoAtor(p) : null;
    const c = p.corpo;
    if (!c.nome || c.nome.length < 3) throw invalido({ nome: ['O nome deve ter entre 3 e 150 caracteres.'] });
    if (c.codigoInep && !/^\d{8}$/.test(c.codigoInep)) {
      throw invalido({ codigoInep: ['O código INEP tem 8 dígitos.'] });
    }
    const outras = this.banco.unidades.filter((u) => u.clienteId === tenant && u.id !== atual?.id);
    if (outras.some((u) => igual(u.nome, c.nome))) throw duplicado('nome');
    if (c.codigoInep && outras.some((u) => u.codigoInep === c.codigoInep)) throw duplicado('código INEP');
    const codigo = 1 + Math.max(0, ...this.banco.unidades.filter((u) => u.clienteId === tenant).map((u) => u.codigo ?? 0));
    const unidade: UnidadeMock = atual ?? ({ id: novoId(), clienteId: tenant, codigo, criadoEm: agora() } as UnidadeMock);
    Object.assign(unidade, {
      nome: c.nome,
      codigoInep: c.codigoInep || null,
      distrito: c.distrito || null,
      ativo: c.ativo ?? true,
      atualizadoEm: agora(),
    });
    if (!atual) this.banco.unidades.push(unidade);
    return this.publicarUnidade(unidade);
  }

  private desativarUnidade(p: Pedido): undefined {
    this.escritaDeUnidade(p);
    this.desativar(this.unidadeDoAtor(p));
  }

  /* ---------- usuários e vínculos ---------- */

  private usuarioVisivel(ator: Ator, u: UsuarioMock): boolean {
    if (ator.perfil === 'AdminGeral') return true;
    if (u.empresaId !== ator.usuario.empresaId) return false;
    if (ator.perfil === 'AdminEmpresa') return u.perfil !== 'AdminGeral';
    return ORDEM_PERFIL[u.perfil] <= ORDEM_PERFIL.AdminCliente && u.vinculos.some((v) => v.clienteId === ator.cliente_id);
  }

  private usuarioDoAtor(p: Pedido): UsuarioMock {
    const ator = this.exigir(p, 'AdminCliente');
    const usuario = this.banco.usuarios.find((u) => u.id === p.ids[0]);
    if (!usuario || !this.usuarioVisivel(ator, usuario)) throw naoEncontrado();
    return usuario;
  }

  private publicarUsuario({ senha: _senha, vinculos, ...usuario }: UsuarioMock) {
    return { ...usuario, quantidadeVinculos: vinculos.length };
  }

  private verUsuario(u: UsuarioMock) {
    const { quantidadeVinculos: _q, ...usuario } = this.publicarUsuario(u);
    return { ...usuario, vinculos: u.vinculos.map((v) => this.publicarVinculo(v)) };
  }

  private publicarVinculo(v: UsuarioMock['vinculos'][number]) {
    return {
      ...v,
      clienteNome: this.banco.clientes.find((c) => c.id === v.clienteId)?.nome ?? '',
      unidadeNome: this.banco.unidades.find((u) => u.id === v.unidadeId)?.nome ?? null,
    };
  }

  private listarUsuarios(p: Pedido) {
    const ator = this.exigir(p, 'AdminCliente');
    const perfil = p.params.get('perfil');
    const itens = this.banco.usuarios
      .filter((u) => this.usuarioVisivel(ator, u) && (!perfil || u.perfil === perfil))
      .map((u) => this.publicarUsuario(u));
    return this.paginar(itens, p.params, (u) => [u.nome, u.email]);
  }

  private validarPerfil(ator: Ator, perfil: Perfil): void {
    if (ORDEM_PERFIL[perfil] === undefined || ORDEM_PERFIL[perfil] > ORDEM_PERFIL[ator.perfil]) {
      throw invalido({ perfil: ['Perfil acima do permitido.'] });
    }
  }

  private novoUsuario(empresaId: string | null, nome: string, email: string, perfil: Perfil, senha = SENHA_MOCK): UsuarioMock {
    const usuario: UsuarioMock = {
      id: novoId(),
      empresaId,
      nome,
      email,
      perfil,
      ativo: true,
      trocaSenhaObrigatoria: true,
      ultimoAcessoEm: null,
      criadoEm: agora(),
      atualizadoEm: agora(),
      senha,
      vinculos: [],
    };
    this.banco.usuarios.push(usuario);
    return usuario;
  }

  private escritaDeConta(p: Pedido): Ator {
    const ator = this.exigir(p, 'AdminCliente');
    if (ator.unidade_id) throw negado();
    return ator;
  }

  private criarUsuario(p: Pedido) {
    const ator = this.escritaDeConta(p);
    const c = p.corpo;
    this.validarPerfil(ator, c.perfil);
    const email = String(c.email ?? '').toLowerCase();
    const propria = ator.usuario.empresaId;
    if (ator.perfil !== 'AdminGeral' && c.empresaId && c.empresaId !== propria) throw negado();
    const empresaId: string | null = ator.perfil === 'AdminGeral' ? (c.empresaId ?? null) : propria;
    if (!empresaId && c.perfil !== 'AdminGeral') throw invalido({ empresaId: ['Informe a empresa.'] });
    if (this.banco.usuarios.some((u) => u.email === email)) throw duplicado('e-mail');
    const vinculos = (c.vinculos ?? []) as { clienteId: string; unidadeId: string | null }[];
    if (vinculos.length && !aceitaVinculos(c.perfil)) {
      throw invalido({ vinculos: ['Este perfil não aceita vínculos.'] });
    }
    for (const v of vinculos) this.validarVinculo(ator, empresaId, v.clienteId, v.unidadeId);
    const senhaTemporaria = senhaAleatoria();
    const usuario = this.novoUsuario(empresaId, c.nome, email, c.perfil, senhaTemporaria);
    usuario.vinculos = vinculos.map((v) => ({ id: novoId(), clienteId: v.clienteId, unidadeId: v.unidadeId, criadoEm: agora() }));
    return { ...this.verUsuario(usuario), senhaTemporaria };
  }

  private outroUsuario(p: Pedido): UsuarioMock {
    this.escritaDeConta(p);
    const usuario = this.usuarioDoAtor(p);
    if (usuario.id === this.ator(p).sub) throw negado();
    return usuario;
  }

  private atualizarUsuario(p: Pedido) {
    const ator = this.escritaDeConta(p);
    const usuario = this.usuarioDoAtor(p);
    const c = p.corpo;
    const email = String(c.email ?? '').toLowerCase();
    const ativo = c.ativo ?? true;
    const mudouAcesso = c.perfil !== usuario.perfil || ativo !== usuario.ativo;
    if (usuario.id === ator.sub && mudouAcesso) throw negado();
    this.validarPerfil(ator, c.perfil);
    if (this.banco.usuarios.some((u) => u.id !== usuario.id && u.email === email)) throw duplicado('e-mail');
    if (!aceitaVinculos(c.perfil)) usuario.vinculos = [];
    if (mudouAcesso) this.revogar((r) => r.usuarioId === usuario.id);
    Object.assign(usuario, { nome: c.nome, email, perfil: c.perfil, ativo, atualizadoEm: agora() });
    return this.verUsuario(usuario);
  }

  private desativarUsuario(p: Pedido): undefined {
    const usuario = this.outroUsuario(p);
    this.desativar(usuario);
    this.revogar((r) => r.usuarioId === usuario.id);
  }

  private redefinirSenha(p: Pedido) {
    const usuario = this.outroUsuario(p);
    usuario.senha = senhaAleatoria();
    usuario.trocaSenhaObrigatoria = true;
    this.revogar((r) => r.usuarioId === usuario.id);
    return { usuarioId: usuario.id, senhaTemporaria: usuario.senha };
  }

  private vinculos(ator: Ator, usuario: UsuarioMock) {
    return usuario.vinculos
      .filter((v) => ator.perfil !== 'AdminCliente' || v.clienteId === ator.cliente_id)
      .map((v) => this.publicarVinculo(v));
  }

  private validarVinculo(ator: Ator, empresaId: string | null, clienteId: string, unidadeId: string | null): void {
    const cliente = this.banco.clientes.find((c) => c.id === clienteId);
    if (!cliente || cliente.empresaId !== empresaId) throw naoEncontrado();
    if (ator.perfil === 'AdminCliente' && clienteId !== ator.cliente_id) throw naoEncontrado();
    if (unidadeId && !this.banco.unidades.some((u) => u.id === unidadeId && u.clienteId === clienteId)) {
      throw invalido({ unidadeId: ['A unidade não é deste cliente.'] });
    }
  }

  private vincular(p: Pedido) {
    const usuario = this.outroUsuario(p);
    const clienteId = p.ids[1];
    const unidadeId = (p.corpo?.unidadeId as string | null) ?? null;
    if (!aceitaVinculos(usuario.perfil)) throw invalido({ perfil: ['Este perfil não aceita vínculos.'] });
    this.validarVinculo(this.ator(p), usuario.empresaId, clienteId, unidadeId);
    let vinculo = usuario.vinculos.find((v) => v.clienteId === clienteId);
    if (vinculo) vinculo.unidadeId = unidadeId;
    else usuario.vinculos.push((vinculo = { id: novoId(), clienteId, unidadeId, criadoEm: agora() }));
    return this.publicarVinculo(vinculo);
  }

  private desvincular(p: Pedido): undefined {
    const usuario = this.outroUsuario(p);
    const ator = this.ator(p);
    const clienteId = p.ids[1];
    if (ator.perfil === 'AdminCliente' && clienteId !== ator.cliente_id) throw naoEncontrado();
    usuario.vinculos = usuario.vinculos.filter((v) => v.clienteId !== clienteId);
    this.revogar((r) => r.usuarioId === usuario.id && r.clienteId === clienteId);
  }

  private perfis(ator: Ator): PerfilCatalogo[] {
    if (ORDEM_PERFIL[ator.perfil] < ORDEM_PERFIL.AdminCliente) throw negado();
    return (Object.keys(ORDEM_PERFIL) as Perfil[])
      .filter((p) => ORDEM_PERFIL[p] <= ORDEM_PERFIL[ator.perfil])
      .map((codigo) => ({
        codigo,
        nome: NOME_PERFIL[codigo],
        nivel: codigo === 'AdminGeral' ? 'Plataforma' : codigo === 'AdminEmpresa' ? 'Empresa' : 'Cliente',
        ordem: ORDEM_PERFIL[codigo],
      }));
  }

  /* ---------- apoio ---------- */

  private paginar<T extends { nome: string; ativo: boolean }>(
    itens: T[],
    params: URLSearchParams,
    campos: (item: T) => (string | null)[],
  ) {
    const pagina = Number(params.get('pagina') ?? 1);
    const tamanho = Number(params.get('tamanho') ?? 20);
    if (pagina < 1 || tamanho < 1 || tamanho > 100) {
      throw new MockErro(400, 'requisicao-invalida', 'Paginação inválida.');
    }
    const busca = semAcento(params.get('busca') ?? '');
    const ativo = params.get('ativo');
    const filtrados = itens
      .filter((i) => ativo === null || String(i.ativo) === ativo)
      .filter((i) => !busca || campos(i).some((c) => semAcento(c ?? '').includes(busca)))
      .sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'));
    return {
      itens: filtrados.slice((pagina - 1) * tamanho, pagina * tamanho),
      total: filtrados.length,
      pagina,
      tamanho,
    };
  }

  private marca(alvo: { id: string; nome: string; logoUrl: string | null }) {
    return { id: alvo.id, nome: alvo.nome, logoUrl: alvo.logoUrl };
  }

  private temaEfetivo(empresa: EmpresaMock, cliente?: TemaParcial | null): Tema {
    return {
      corPrimaria: cliente?.corPrimaria ?? empresa.tema?.corPrimaria ?? TEMA_PADRAO.corPrimaria,
      corSecundaria: cliente?.corSecundaria ?? empresa.tema?.corSecundaria ?? TEMA_PADRAO.corSecundaria,
    };
  }

  private validarMarca(c: { nome?: string; slug?: string }): void {
    if (!c.nome || c.nome.length < 3) throw invalido({ nome: ['O nome deve ter entre 3 e 150 caracteres.'] });
    if (!c.slug || !/^[a-z0-9]+(-[a-z0-9]+)*$/.test(c.slug)) throw invalido({ slug: ['Slug inválido.'] });
  }

  private dominioLivre(dominio: string | null | undefined, ignorar?: string): void {
    if (!dominio) return;
    const todos = [...this.banco.empresas, ...this.banco.clientes];
    if (todos.some((x) => x.id !== ignorar && x.dominio === dominio)) throw duplicado('domínio');
  }

  private desativar(alvo: { ativo: boolean; atualizadoEm: string }): undefined {
    alvo.ativo = false;
    alvo.atualizadoEm = agora();
  }

  private revogar(filtro: (r: BancoMock['refresh'][string]) => boolean): void {
    Object.values(this.banco.refresh)
      .filter(filtro)
      .forEach((r) => (r.revogado = true));
  }
}

const igual = (a: string, b: string) => a.toLowerCase() === String(b).toLowerCase();
const senhaAleatoria = () => `Tmp-${novoId().slice(0, 4)}-${novoId().slice(0, 4).toUpperCase()}9x`;
