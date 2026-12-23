import { APIRequestContext, APIResponse, Page, expect } from '@playwright/test';
import { join } from 'node:path';
import { crc32, deflateSync } from 'node:zlib';

/*
 * O que os roteiros do cartão desenhado têm em comum: a empresa, o cliente e o AdminCliente criados
 * pela API (dados fictícios, sufixo único). `E2E_CAPTURAS` grava as telas na pasta informada.
 */
const email = process.env['E2E_ADMIN_EMAIL'] ?? '';
const senha = process.env['E2E_ADMIN_SENHA'] ?? '';
const senhaNova = process.env['E2E_ADMIN_SENHA_NOVA'] ?? '';
const capturas = process.env['E2E_CAPTURAS'] ?? '';

export const temCredenciais = Boolean(email && senha);

export const SENHA_DAS_CONTAS = 'Conta-Segura-2026';
export const LARGURA_DO_MASTER = 2480;

export interface Sessao {
  accessToken: string;
  trocaSenhaObrigatoria: boolean;
}

export async function corpo<T>(resposta: APIResponse, status: number): Promise<T> {
  expect(resposta.status(), `${resposta.url()}: ${await resposta.text()}`).toBe(status);
  return (await resposta.json()) as T;
}

export const bearer = (s: Sessao) => ({ Authorization: `Bearer ${s.accessToken}` });

const login = (api: APIRequestContext, conta: string, segredo: string, dominio: string | null) =>
  api.post('/api/v1/auth/login', {
    data: { email: conta, senha: segredo, dominio, manterConectado: false },
  });

async function trocarSenha(
  api: APIRequestContext,
  sessao: Sessao,
  senhaAtual: string,
  novaSenha: string,
): Promise<Sessao> {
  return corpo<Sessao>(
    await api.post('/api/v1/auth/trocar-senha', {
      headers: bearer(sessao),
      data: { senhaAtual, novaSenha },
    }),
    200,
  );
}

async function adminGeral(api: APIRequestContext): Promise<Sessao> {
  let usada = senha;
  let resposta = await login(api, email, usada, null);
  if (resposta.status() === 401 && senhaNova) {
    usada = senhaNova;
    resposta = await login(api, email, usada, null);
  }
  const sessao = await corpo<Sessao>(resposta, 200);
  if (!sessao.trocaSenhaObrigatoria) return sessao;
  expect(senhaNova, 'defina E2E_ADMIN_SENHA_NOVA para o primeiro acesso').not.toBe('');
  return trocarSenha(api, sessao, usada, senhaNova);
}

/** Primeiro acesso de uma conta recém-criada: entra com a senha temporária e a troca. */
async function ativar(
  api: APIRequestContext,
  conta: string,
  temporaria: string,
  dominio: string,
): Promise<Sessao> {
  const sessao = await corpo<Sessao>(await login(api, conta, temporaria, dominio), 200);
  return trocarSenha(api, sessao, temporaria, SENHA_DAS_CONTAS);
}

/** PNG liso de uma cor, para o logo do cliente. */
export function png(largura: number, altura: number, [r, g, b]: [number, number, number]): Buffer {
  const bloco = (tipo: string, dados: Buffer) => {
    const conteudo = Buffer.concat([Buffer.from(tipo, 'ascii'), dados]);
    const tamanho = Buffer.alloc(4);
    tamanho.writeUInt32BE(dados.length);
    const soma = Buffer.alloc(4);
    soma.writeUInt32BE(crc32(conteudo));
    return Buffer.concat([tamanho, conteudo, soma]);
  };
  const cabecalho = Buffer.alloc(13);
  cabecalho.writeUInt32BE(largura, 0);
  cabecalho.writeUInt32BE(altura, 4);
  cabecalho.set([8, 2, 0, 0, 0], 8);
  const linha = Buffer.concat([
    Buffer.from([0]),
    Buffer.from(Array(largura).fill([r, g, b]).flat()),
  ]);
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    bloco('IHDR', cabecalho),
    bloco('IDAT', deflateSync(Buffer.concat(Array<Buffer>(altura).fill(linha)))),
    bloco('IEND', Buffer.alloc(0)),
  ]);
}

export interface Cenario {
  dominio: string;
  email: string;
  sessao: Sessao;
}

/** Empresa, cliente com logo e AdminCliente já com a senha definitiva. */
export async function prepararCliente(api: APIRequestContext): Promise<Cenario> {
  const sufixo = Date.now().toString(36);
  const geral = await adminGeral(api);

  const dominioDaEmpresa = `e2e-${sufixo}.test`;
  const empresa = await corpo<{
    id: string;
    administrador: { email: string; senhaTemporaria: string };
  }>(
    await api.post('/api/v1/empresas', {
      headers: bearer(geral),
      data: {
        nome: `Empresa Desenho ${sufixo}`,
        slug: `empresa-desenho-${sufixo}`,
        dominio: dominioDaEmpresa,
        administrador: { nome: 'Administrador E2E', email: `empresa-${sufixo}@e2e.exemplo.test` },
      },
    }),
    201,
  );
  const daEmpresa = await ativar(
    api,
    empresa.administrador.email,
    empresa.administrador.senhaTemporaria,
    dominioDaEmpresa,
  );

  const dominio = `rede-${sufixo}.test`;
  const cliente = await corpo<{ id: string }>(
    await api.post('/api/v1/clientes', {
      headers: bearer(daEmpresa),
      data: {
        empresaId: empresa.id,
        nome: `Rede Desenho ${sufixo}`,
        slug: `rede-desenho-${sufixo}`,
        dominio,
      },
    }),
    201,
  );
  const logo = await api.put(`/api/v1/clientes/${cliente.id}/logo`, {
    headers: bearer(geral),
    multipart: {
      arquivo: { name: 'logo.png', mimeType: 'image/png', buffer: png(600, 240, [20, 60, 140]) },
    },
  });
  expect(logo.ok(), await logo.text()).toBe(true);

  const usuario = await corpo<{ email: string; senhaTemporaria: string }>(
    await api.post('/api/v1/usuarios', {
      headers: bearer(daEmpresa),
      data: {
        nome: 'Gestor E2E',
        email: `gestor-${sufixo}@e2e.exemplo.test`,
        perfil: 'AdminCliente',
        vinculos: [{ clienteId: cliente.id }],
      },
    }),
    201,
  );
  return {
    dominio,
    email: usuario.email,
    sessao: await ativar(api, usuario.email, usuario.senhaTemporaria, dominio),
  };
}

export interface TemplateNaApi {
  temMaster: boolean;
  origemMaster: string;
  /** `null` = o padrão da versão do .txt. */
  qtdFlags: number | null;
  qtdCodigoDeficiencia: number;
  layoutPublicado: { versao: number } | null;
  posicoes: { x: number; y: number }[];
}

export const lerTemplate = async (api: APIRequestContext, sessao: Sessao, id: string) =>
  corpo<TemplateNaApi>(await api.get(`/api/v1/templates/${id}`, { headers: bearer(sessao) }), 200);

export async function capturar(page: Page, nome: string): Promise<void> {
  if (!capturas) return;
  // Sem rolagem, o cabeçalho fixo não cobre o meio da captura.
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: join(capturas, `${nome}.png`), fullPage: true });
}
