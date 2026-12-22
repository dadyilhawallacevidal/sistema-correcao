import { Page, expect, test } from '@playwright/test';

const email = process.env['E2E_ADMIN_EMAIL'] ?? '';
/** Senha atual do AdminGeral (a temporária, no primeiro acesso). */
const senha = process.env['E2E_ADMIN_SENHA'] ?? '';
/** Senha definida quando a troca é obrigatória; em rodadas seguintes é a que vale. */
const senhaNova = process.env['E2E_ADMIN_SENHA_NOVA'] ?? '';

async function enviarLogin(page: Page, tentativa: string): Promise<number> {
  await page.getByLabel('E-mail').fill(email);
  await page.getByLabel('Senha').fill(tentativa);
  const [resposta] = await Promise.all([
    page.waitForResponse((r) => r.url().endsWith('/api/v1/auth/login')),
    page.getByRole('button', { name: 'Entrar' }).click(),
  ]);
  return resposta.status();
}

async function entrar(page: Page): Promise<void> {
  await page.goto('/login');
  let usada = senha;
  let status = await enviarLogin(page, usada);
  if (status === 401 && senhaNova) {
    usada = senhaNova;
    status = await enviarLogin(page, usada);
  }
  expect(status, 'login do AdminGeral').toBe(200);

  await page.waitForURL(/\/(dashboard|trocar-senha)$/);
  if (page.url().endsWith('/trocar-senha')) {
    expect(senhaNova, 'defina E2E_ADMIN_SENHA_NOVA para o primeiro acesso').not.toBe('');
    await page.getByLabel('Senha atual').fill(usada);
    await page.getByLabel('Nova senha', { exact: true }).fill(senhaNova);
    await page.getByLabel('Confirme a nova senha').fill(senhaNova);
    await page.getByRole('button', { name: 'Salvar nova senha' }).click();
    await page.waitForURL(/\/dashboard$/);
  }
}

test('AdminGeral cria uma empresa e sai', async ({ page }) => {
  test.skip(!email || !senha, 'defina E2E_ADMIN_EMAIL e E2E_ADMIN_SENHA');
  const sufixo = Date.now().toString(36);
  const nome = `Empresa E2E ${sufixo}`;

  await entrar(page);

  await page.getByRole('navigation').getByRole('link', { name: 'Empresas e clientes' }).click();
  await expect(page).toHaveURL(/\/admin\/empresas$/);
  await page.getByRole('link', { name: '+ Nova empresa' }).click();

  await page.getByLabel('Nome', { exact: true }).fill(nome);
  await expect(page.getByLabel('Identificador (slug)')).toHaveValue(`empresa-e2e-${sufixo}`);
  await page.getByLabel('Nome do administrador').fill('Administrador E2E');
  await page.getByLabel('E-mail do administrador').fill(`admin-${sufixo}@e2e.exemplo.test`);

  const [criacao] = await Promise.all([
    page.waitForResponse(
      (r) => r.url().endsWith('/api/v1/empresas') && r.request().method() === 'POST',
    ),
    page.getByRole('button', { name: 'Salvar' }).click(),
  ]);
  expect(criacao.status()).toBe(201);

  const dialogo = page.getByRole('dialog', { name: 'Senha temporária' });
  await expect(dialogo.locator('[data-teste="segredo"]')).not.toBeEmpty();
  await dialogo.getByRole('button', { name: 'Já anotei' }).click();
  await expect(page).toHaveURL(/\/admin\/empresas\/[0-9a-f-]{36}$/);

  await page.getByRole('link', { name: 'Voltar' }).click();
  await page.getByLabel('Buscar por nome, slug ou domínio').fill(nome);
  const linha = page.getByRole('row').filter({ hasText: nome });
  await expect(linha).toBeVisible();
  await expect(linha).toContainText('Ativo');

  await page.locator('app-header .quem').click();
  await page.locator('[data-teste="sair"]').click();
  await expect(page).toHaveURL(/\/login$/);
  // A sessão acabou mesmo: a área autenticada volta para o login.
  await page.goto('/admin/empresas');
  await expect(page).toHaveURL(/\/login/);
});
