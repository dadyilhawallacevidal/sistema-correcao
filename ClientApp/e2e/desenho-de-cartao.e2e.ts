import { Locator, Page, expect, test } from '@playwright/test';
import {
  LARGURA_DO_MASTER,
  SENHA_DAS_CONTAS,
  bearer,
  capturar,
  corpo,
  lerTemplate,
  prepararCliente,
  temCredenciais,
} from './apoio';

/*
 * US1.1 a US1.5 contra a API real: desenhar um cartão, renderizar e publicar.
 */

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
  test.skip(!temCredenciais, 'defina E2E_ADMIN_EMAIL e E2E_ADMIN_SENHA');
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
