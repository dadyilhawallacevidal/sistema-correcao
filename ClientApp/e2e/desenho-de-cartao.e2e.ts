import { APIRequestContext, APIResponse, Locator, Page, expect, test } from '@playwright/test';
import { join } from 'node:path';
import { crc32, deflateSync } from 'node:zlib';

/*
 * US1.1 a US1.5 contra a API real: desenhar um cartão, renderizar e publicar. A empresa, o cliente e
 * o AdminCliente são criados pela API (dados fictícios, sufixo único). `E2E_CAPTURAS` grava as telas
 * do fluxo na pasta informada.
 */
const email = process.env['E2E_ADMIN_EMAIL'] ?? '';
const senha = process.env['E2E_ADMIN_SENHA'] ?? '';
const senhaNova = process.env['E2E_ADMIN_SENHA_NOVA'] ?? '';
const capturas = process.env['E2E_CAPTURAS'] ?? '';

const SENHA_DAS_CONTAS = 'Conta-Segura-2026';
const LARGURA_DO_MASTER = 2480;

interface Sessao {
  accessToken: string;
  trocaSenhaObrigatoria: boolean;
}

async function corpo<T>(resposta: APIResponse, status: number): Promise<T> {
  expect(resposta.status(), `${resposta.url()}: ${await resposta.text()}`).toBe(status);
  return (await resposta.json()) as T;
}

const bearer = (s: Sessao) => ({ Authorization: `Bearer ${s.accessToken}` });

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
function png(largura: number, altura: number, [r, g, b]: [number, number, number]): Buffer {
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

interface Cenario {
  dominio: string;
  email: string;
  sessao: Sessao;
}

/** Empresa, cliente com logo e AdminCliente já com a senha definitiva. */
async function prepararCliente(api: APIRequestContext): Promise<Cenario> {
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

interface TemplateNaApi {
  temMaster: boolean;
  origemMaster: string;
  /** `null` = o padrão da versão do .txt. */
  qtdFlags: number | null;
  qtdCodigoDeficiencia: number;
  layoutPublicado: { versao: number } | null;
  posicoes: { x: number; y: number }[];
}

const lerTemplate = async (api: APIRequestContext, sessao: Sessao, id: string) =>
  corpo<TemplateNaApi>(await api.get(`/api/v1/templates/${id}`, { headers: bearer(sessao) }), 200);

async function capturar(page: Page, nome: string): Promise<void> {
  if (!capturas) return;
  // Sem rolagem, o cabeçalho fixo não cobre o meio da captura.
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: join(capturas, `${nome}.png`), fullPage: true });
}

/** Arrasta um componente da paleta até o ponto (`x`, `y`) da página, em pontos do master. */
async function arrastar(page: Page, chave: string, x: number, y: number): Promise<void> {
  const botao = await page
    .locator(`app-paleta-componentes button[data-item="${chave}"]`)
    .boundingBox();
  const papel = await page.locator('app-pagina-desenho svg.papel').boundingBox();
  const escala = papel!.width / LARGURA_DO_MASTER;
  await page.mouse.move(botao!.x + botao!.width / 2, botao!.y + botao!.height / 2);
  await page.mouse.down();
  await page.mouse.move(papel!.x + x * escala, papel!.y + y * escala, { steps: 12 });
  await page.mouse.up();
}

/** Posição e tamanho de cada componente, para conferir que o rascunho reabre igual. */
const desenhoNaTela = (componentes: Locator) =>
  componentes.evaluateAll((grupos) =>
    grupos
      .map((g) => {
        const caixa = g.querySelector('rect.alvo')!;
        const medidas = ['x', 'y', 'width', 'height'].map((a) => caixa.getAttribute(a));
        return `${g.getAttribute('data-id')}: ${medidas.join(' ')}`;
      })
      .sort(),
  );

test('AdminCliente desenha o cartão, renderiza e publica', async ({ page, request }) => {
  test.skip(!email || !senha, 'defina E2E_ADMIN_EMAIL e E2E_ADMIN_SENHA');
  test.setTimeout(300_000);
  const cenario = await prepararCliente(request);
  await page.setViewportSize({ width: 1600, height: 1800 });

  await page.goto(`/login?dominio=${cenario.dominio}`);
  await page.getByLabel('E-mail').fill(cenario.email);
  await page.getByLabel('Senha').fill(SENHA_DAS_CONTAS);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await page.waitForURL(/\/dashboard$/);

  // US1.2: o cadastro desenhado leva direto ao editor.
  await page.goto('/templates');
  await page.getByRole('link', { name: '+ Novo template' }).click();
  await page.getByLabel('Nome', { exact: true }).fill('Cartão desenhado E2E');
  await page.getByLabel('Código do QR').fill('101');
  await page.getByLabel('Questões', { exact: true }).fill('40');
  await page.getByLabel('Alternativas por questão').fill('4');
  await page.getByLabel('Origem do master').selectOption({ label: 'Desenhar no sistema' });
  await capturar(page, '01-cadastro-desenhar-no-sistema');
  await page.getByRole('button', { name: 'Salvar' }).click();
  await page.waitForURL(/\/templates\/[0-9a-f-]{36}\/desenho$/);
  const id = new URL(page.url()).pathname.split('/')[2];

  const inicial = await lerTemplate(request, cenario.sessao, id);
  expect(inicial).toMatchObject({
    origemMaster: 'Desenho',
    temMaster: false,
    qtdCodigoDeficiencia: 0,
    qtdFlags: null,
  });
  const { perfil } = await corpo<{ perfil: { flags: string[] } }>(
    await request.get(`/api/v1/templates/${id}/desenho`, { headers: bearer(cenario.sessao) }),
    200,
  );
  expect(perfil.flags.length).toBeGreaterThan(0);

  // US1.1 e US1.3: o desenho novo traz a identificação e a estrutura; os componentes obrigatórios
  // são apagados e arrastados de novo da paleta.
  const componentes = page.locator('app-pagina-desenho g.elemento');
  await expect(componentes).toHaveCount(7);
  for (const chave of ['qr', 'nome', 'matricula', 'turma', 'unidade']) {
    await page.locator(`app-pagina-desenho g.elemento[data-id="${chave}"]`).click();
    await page.keyboard.press('Delete');
  }
  await expect(componentes).toHaveCount(2);

  const obrigatorios: [string, number, number][] = [
    ['qr', 150, 150],
    ['nome', 700, 180],
    ['matricula', 700, 270],
    ['turma', 700, 350],
    ['unidade', 700, 430],
    ['flags', 192, 900],
    ['grade', 306, 1600],
    ['logo-cliente', 700, 540],
  ];
  for (const [chave, x, y] of obrigatorios) await arrastar(page, chave, x, y);
  await expect(componentes).toHaveCount(10);

  await page.getByRole('button', { name: 'Salvar rascunho' }).click();
  await expect(page.locator('[data-teste="situacao"]')).toContainText('Salvo (revisão 1)');
  await expect(page.getByRole('region', { name: 'Problemas do desenho' })).toContainText(
    'Nenhum problema',
  );
  const salvo = await desenhoNaTela(componentes);
  await capturar(page, '02-editor');

  await page.reload();
  await expect(componentes).toHaveCount(10);
  expect(await desenhoNaTela(componentes)).toEqual(salvo);

  // US1.4: a versão nasce em rascunho e o master continua o mesmo (nenhum).
  await page.getByRole('button', { name: 'Renderizar e extrair' }).click();
  const dialogo = page.getByRole('dialog');
  await dialogo.getByLabel('Motivo').fill('Primeira versão desenhada');
  await dialogo.getByRole('button', { name: 'Renderizar' }).click();
  await expect(page.getByText('Versão 1 gerada em rascunho.')).toBeVisible({ timeout: 180_000 });
  expect(await lerTemplate(request, cenario.sessao, id)).toMatchObject({
    temMaster: false,
    layoutPublicado: null,
  });

  await page.getByRole('link', { name: 'Publicar na tela do template' }).click();
  await expect(page.getByRole('link', { name: 'Abrir editor' })).toBeVisible();
  await expect(page.locator('app-master-envio, app-extracao-layout')).toHaveCount(0);
  const versao = page.getByRole('row').filter({ hasText: 'v1' });
  await expect(versao).toContainText('Rascunho');
  await expect(versao).toContainText('Desenho');
  await expect(versao).toContainText('Confere com o cadastro');

  const previa = page.locator('app-previa-layout');
  await expect(previa.locator('[data-teste="origem"]')).toHaveText('Desenho');
  // As bolhas vêm desenhadas pelo servidor na imagem; as marcações são as cinco posições da versão.
  await expect(previa.locator('app-visualizador-imagem img')).toBeVisible();
  await expect(previa.locator('app-visualizador-imagem svg rect')).toHaveCount(5);
  // O cartão inteiro na área, para a captura.
  const reduzir = previa.getByRole('button', { name: 'Reduzir' });
  await reduzir.click();
  await reduzir.click();
  const area = previa.locator('app-visualizador-imagem .area');
  for (let i = 0; i < 5; i++) await area.press('ArrowDown');
  await capturar(page, '03-previa-com-bolhas');

  // US1.5: publicar promove o master e as posições.
  await versao.getByRole('button', { name: 'Publicar' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Publicar' }).click();
  await expect(versao).toContainText('Publicada');
  await capturar(page, '04-versao-publicada');
  const publicado = await lerTemplate(request, cenario.sessao, id);
  expect(publicado).toMatchObject({ temMaster: true, layoutPublicado: { versao: 1 } });
  expect(publicado.posicoes.filter((p) => p.x > 0 && p.y > 0)).toHaveLength(5);

  await page.getByRole('link', { name: 'Situação', exact: true }).click();
  await page.getByRole('button', { name: 'Ativar' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Ativar' }).click();
  await expect(page.locator('app-page-header')).toContainText('Ativo');
});
