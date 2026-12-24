import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { crc32, deflateSync } from 'node:zlib';
import {
  LARGURA_DO_MASTER,
  SENHA_DAS_CONTAS,
  Sessao,
  bearer,
  capturar,
  corpo,
  lerTemplate,
  prepararCliente,
  temCredenciais,
} from './apoio';

/*
 * Roteiro manual do quickstart da feature 002 contra a API real: um cartão enviado como arquivo vai
 * para o editor com o conteúdo recuperado, ganha estilo, fundo, marca d'água e imagem, e é publicado.
 * O "arquivo" sintético é o master que o próprio sistema desenha, enviado num template novo.
 */
const ALTURA_DO_MASTER = 3508;

/**
 * Um selo quadrado de traço, em cinza sobre branco: um bloco maciço atrapalharia o alinhamento da
 * leitura, e um anel seria contado como bolha na extração.
 */
function brasao(lado = 240): Buffer {
  const bloco = (tipo: string, dados: Buffer) => {
    const conteudo = Buffer.concat([Buffer.from(tipo, 'ascii'), dados]);
    const tamanho = Buffer.alloc(4);
    tamanho.writeUInt32BE(dados.length);
    const soma = Buffer.alloc(4);
    soma.writeUInt32BE(crc32(conteudo));
    return Buffer.concat([tamanho, conteudo, soma]);
  };
  const cabecalho = Buffer.alloc(13);
  cabecalho.writeUInt32BE(lado, 0);
  cabecalho.writeUInt32BE(lado, 4);
  cabecalho.set([8, 0, 0, 0, 0], 8);
  const meio = lado / 2;
  const linhas = Array.from({ length: lado }, (_, y) => {
    const linha = Buffer.alloc(lado + 1, 255);
    linha[0] = 0;
    for (let x = 0; x < lado; x++) {
      const borda = Math.min(x, y, lado - 1 - x, lado - 1 - y) < lado / 16;
      const diagonal = Math.abs(x - y) < lado / 24;
      const faixa = Math.abs(y - meio) < lado / 30;
      if (borda || diagonal || faixa) linha[x + 1] = 40;
    }
    return linha;
  });
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    bloco('IHDR', cabecalho),
    bloco('IDAT', deflateSync(Buffer.concat(linhas))),
    bloco('IEND', Buffer.alloc(0)),
  ]);
}

const campo = (id: string, y: number, nome: string, largura: number, altura: number) => ({
  id,
  tipo: 'CampoAluno',
  x: 700,
  y,
  campo: nome,
  largura,
  altura,
  tamanhoFonte: 11,
});

const texto = (id: string, x: number, y: number, largura: number, conteudo: string) => ({
  id,
  tipo: 'Texto',
  x,
  y,
  largura,
  altura: 130,
  texto: conteudo,
  tamanhoFonte: 10,
});

/** O cartão sintético: título, instrução, logo, linha, moldura, bolhas e flags. */
const documentoDeOrigem = (imagemId: string) => ({
  versaoEsquema: 2,
  pagina: { largura: LARGURA_DO_MASTER, altura: ALTURA_DO_MASTER },
  bolha: { raio: 23, espessura: 3 },
  elementos: [
    { id: 'qr', tipo: 'Qr', x: 100, y: 100, largura: 540, altura: 540 },
    campo('nome', 180, 'Nome', 1600, 70),
    campo('matricula', 270, 'Matricula', 700, 60),
    campo('turma', 350, 'Turma', 900, 60),
    campo('unidade', 430, 'Unidade', 1600, 60),
    {
      id: 'g1',
      tipo: 'GradeDeQuestoes',
      x: 400,
      y: 1600,
      colunas: 2,
      questoesPorColuna: 10,
      primeiraQuestao: 1,
      alternativas: 4,
      passoAlternativa: 90,
      passoQuestao: 90,
      passoColuna: 800,
    },
    {
      id: 'f1',
      tipo: 'QuadroDeFlags',
      x: 400,
      y: 900,
      passoY: 90,
      itens: ['ausente', 'deficiente', 'abandono', 'transferido'].map((nome) => ({
        nome,
        rotulo: nome[0].toUpperCase() + nome.slice(1),
      })),
    },
    { ...texto('titulo', 700, 40, 1600, 'AVALIAÇÃO DIAGNÓSTICA'), tamanhoFonte: 14, negrito: true },
    texto('instrucao', 1200, 900, 1100, 'Preencha todo o círculo.'),
    {
      id: 'linha',
      tipo: 'Linha',
      x: 200,
      y: 750,
      comprimento: 2080,
      orientacao: 'horizontal',
      espessura: 5,
    },
    {
      id: 'moldura',
      tipo: 'Retangulo',
      x: 200,
      y: 1480,
      largura: 1800,
      altura: 1100,
      espessura: 4,
    },
    { id: 'logo', tipo: 'Imagem', x: 1900, y: 2700, largura: 240, altura: 240, imagemId },
  ],
});

async function concluir(api: APIRequestContext, sessao: Sessao, jobId: string): Promise<void> {
  await expect
    .poll(
      async () =>
        (
          await corpo<{ estado: string }>(
            await api.get(`/api/v1/jobs/${jobId}`, { headers: bearer(sessao) }),
            200,
          )
        ).estado,
      { timeout: 180_000 },
    )
    .toBe('Concluido');
}

/** Gera o master sintético num template desenhado e o envia como arquivo num template novo. */
async function cartaoEnviado(api: APIRequestContext, sessao: Sessao): Promise<string> {
  const headers = bearer(sessao);
  const criar = async (codigoQr: number, nome: string, extras: Record<string, unknown>) =>
    (
      await corpo<{ id: string }>(
        await api.post('/api/v1/templates', {
          headers,
          data: { tipo: 'Prova', codigoQr, nome, qtdQuestoes: 20, qtdAlternativas: 4, ...extras },
        }),
        201,
      )
    ).id;

  const origem = await criar(102, 'Origem sintética', { origemMaster: 'Desenho' });
  const imagem = await corpo<{ imagemId: string }>(
    await api.post(`/api/v1/templates/${origem}/desenho/imagens`, {
      headers,
      multipart: { arquivo: { name: 'brasao.png', mimeType: 'image/png', buffer: brasao() } },
    }),
    201,
  );
  await corpo(
    await api.put(`/api/v1/templates/${origem}/desenho`, {
      headers,
      data: { revisao: 0, documento: documentoDeOrigem(imagem.imagemId) },
    }),
    200,
  );
  const geracao = await corpo<{ jobId: string }>(
    await api.post(`/api/v1/templates/${origem}/desenho/renderizar`, {
      headers,
      data: { revisao: 1, motivo: 'Origem' },
    }),
    202,
  );
  await concluir(api, sessao, geracao.jobId);
  await corpo(await api.post(`/api/v1/templates/${origem}/layouts/1/publicar`, { headers }), 200);
  const master = await api.get(`/api/v1/templates/${origem}/master`, { headers });
  expect(master.status()).toBe(200);

  const id = await criar(103, 'Cartão enviado E2E', { qtdFlags: 4, qtdCodigoDeficiencia: 0 });
  await corpo(
    await api.put(`/api/v1/templates/${id}/master`, {
      headers,
      multipart: {
        arquivo: { name: 'master.png', mimeType: 'image/png', buffer: await master.body() },
      },
    }),
    200,
  );
  const extracao = await corpo<{ jobId: string }>(
    await api.post(`/api/v1/templates/${id}/layouts`, { headers, data: { motivo: 'Enviado' } }),
    202,
  );
  await concluir(api, sessao, extracao.jobId);
  await corpo(await api.post(`/api/v1/templates/${id}/layouts/1/publicar`, { headers }), 200);
  return id;
}

interface DesenhoNaApi {
  documento: {
    pagina: { fundo?: { tipo: string; cor?: string }; marcaDagua?: { imagemId: string } };
    elementos: Record<string, unknown>[];
  };
}

/** Clica num ponto vazio da página: sem seleção, o painel mostra as propriedades do cartão. */
async function semSelecao(page: Page): Promise<void> {
  const papel = page.locator('app-pagina-desenho svg.papel');
  const caixa = (await papel.boundingBox())!;
  await papel.click({ position: { x: caixa.width * 0.5, y: caixa.height * 0.95 } });
  await expect(page.locator('#fundo-campo-tipo')).toBeVisible();
}

async function salvar(page: Page, revisao: number): Promise<void> {
  await page.getByRole('button', { name: 'Salvar rascunho' }).click();
  await expect(page.locator('[data-teste="situacao"]')).toContainText(`Salvo (revisão ${revisao})`);
}

test('AdminCliente leva o cartão enviado ao editor, formata e publica', async ({
  page,
  request,
}) => {
  test.skip(!temCredenciais, 'defina E2E_ADMIN_EMAIL e E2E_ADMIN_SENHA');
  test.setTimeout(600_000);
  const cenario = await prepararCliente(request);
  const id = await cartaoEnviado(request, cenario.sessao);
  const lerDesenho = async () =>
    corpo<DesenhoNaApi>(
      await request.get(`/api/v1/templates/${id}/desenho`, { headers: bearer(cenario.sessao) }),
      200,
    );
  await page.setViewportSize({ width: 1600, height: 1800 });
  await page.goto(`/login?dominio=${cenario.dominio}`);
  await page.getByLabel('E-mail').fill(cenario.email);
  await page.getByLabel('Senha').fill(SENHA_DAS_CONTAS);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await page.waitForURL(/\/dashboard$/);

  // US1.1: dois cliques até o editor; o publicado não muda.
  await page.goto(`/templates/${id}`);
  await page.getByRole('link', { name: 'Layout', exact: true }).click();
  await page.getByRole('button', { name: 'Editar no sistema' }).click();
  await expect(page.locator('app-editar-no-sistema')).toContainText('A origem muda para Desenho');
  await capturar(page, '10-editar-no-sistema');
  await page.getByRole('button', { name: 'Confirmar' }).click();
  await page.waitForURL(/\/desenho$/, { timeout: 90_000 });
  const resumo = page.locator('[data-teste="recuperados"]');
  await expect(resumo).toContainText(/[1-9]\d* textos, [1-9]\d* imagens/);
  await expect(page.locator('[data-teste="importado"]')).toBeVisible();
  await capturar(page, '11-recuperado');
  expect(await lerTemplate(request, cenario.sessao, id)).toMatchObject({
    origemMaster: 'Desenho',
    layoutPublicado: { versao: 1 },
  });

  // US2.1: família, itálico, sublinhado e cor de um texto recuperado.
  const recuperado = (await lerDesenho()).documento.elementos.find((e) => e['tipo'] === 'Texto')!;
  const alvo = String(recuperado['id']);
  await page.locator(`app-pagina-desenho g.elemento[data-id="${alvo}"]`).click();
  await page.locator('#campo-familia').selectOption('Liberation Serif');
  await page.locator('#campo-italico').check();
  await page.locator('#campo-sublinhado').check();
  await page.locator('input[data-teste="cor"]').fill('#1040a0');
  await salvar(page, 2);
  expect((await lerDesenho()).documento.elementos.find((e) => e['id'] === alvo)).toMatchObject({
    familia: 'Liberation Serif',
    italico: true,
    sublinhado: true,
    cor: '#1040a0',
  });
  await page.getByRole('button', { name: 'Ver prévia' }).click();
  await expect(page.locator('app-previa-desenho img')).toBeVisible();
  await capturar(page, '12-estilo-e-previa');

  // US3.2: fundo claro passa; fundo escuro é apontado.
  const problemas = page.getByRole('region', { name: 'Problemas do desenho' });
  await semSelecao(page);
  await page.locator('#fundo-campo-tipo').selectOption({ label: 'Cor' });
  await page.locator('input[data-teste="cor-do-fundo"]').fill('#f0f0f0');
  await salvar(page, 3);
  await expect(problemas).toContainText('Nenhum problema');
  await page.locator('input[data-teste="cor-do-fundo"]').fill('#808080');
  await salvar(page, 4);
  await expect(problemas).toContainText('fundo-escuro');
  await page.locator('input[data-teste="cor-do-fundo"]').fill('#f0f0f0');
  await salvar(page, 5);
  await expect(problemas).toContainText('Nenhum problema');

  // US4.3 e US4.5: enviar uma imagem, usá-la como marca d'água e inseri-la; em uso não se apaga.
  await page.getByRole('button', { name: 'Adicionar marca d’água' }).click();
  const marca = page.locator('fieldset[data-bloco="marca"]');
  await marca
    .locator('input[type="file"]')
    .setInputFiles({ name: 'marca.png', mimeType: 'image/png', buffer: brasao(400) });
  await expect.poll(async () => (await lerImagens(request, cenario.sessao, id)).length).toBe(2);
  await expect(page.locator('app-pagina-desenho [data-camada="marca"]')).toBeVisible();
  const enviada = (await lerImagens(request, cenario.sessao, id)).at(-1)!.imagemId;
  await page.locator('app-paleta-componentes button[data-item="imagem"]').click();
  const painel = page.locator('app-paleta-componentes app-imagens-do-template');
  await painel
    .locator(`li[data-imagem="${enviada}"]`)
    .getByRole('button', { name: 'Inserir' })
    .click();
  await expect(painel.locator(`li[data-imagem="${enviada}"]`)).toContainText('em uso');
  await expect(
    painel.locator(`li[data-imagem="${enviada}"]`).getByRole('button', { name: 'Apagar' }),
  ).toBeDisabled();
  // Inserida pelo clique, ela pode cair sobre o QR: o usuário a leva para uma área livre.
  await page.locator('#campo-x').fill('20');
  await page.locator('#campo-y').fill('260');
  await page.locator('#campo-y').blur();
  await capturar(page, '13-marca-e-imagem');
  await salvar(page, 6);
  await expect(problemas).toContainText('Nenhum problema');
  expect((await lerDesenho()).documento.pagina).toMatchObject({
    fundo: { tipo: 'cor', cor: '#f0f0f0' },
    marcaDagua: { imagemId: enviada },
  });

  // US1.5: renderizar, publicar.
  await page.getByRole('button', { name: 'Renderizar e extrair' }).click();
  const dialogo = page.getByRole('dialog');
  await dialogo.getByLabel('Motivo').fill('Cartão editado');
  await dialogo.getByRole('button', { name: 'Renderizar' }).click();
  await expect(page.getByText('Versão 2 gerada em rascunho.')).toBeVisible({ timeout: 180_000 });
  await page.getByRole('link', { name: 'Publicar na tela do template' }).click();
  const versao = page.getByRole('row').filter({ hasText: 'v2' });
  await versao.getByRole('button', { name: 'Publicar' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Publicar' }).click();
  await expect(versao).toContainText('Publicada');
  await capturar(page, '14-publicado');
  expect(await lerTemplate(request, cenario.sessao, id)).toMatchObject({
    layoutPublicado: { versao: 2 },
  });
});

const lerImagens = async (api: APIRequestContext, sessao: Sessao, id: string) =>
  corpo<{ imagemId: string }[]>(
    await api.get(`/api/v1/templates/${id}/desenho/imagens`, { headers: bearer(sessao) }),
    200,
  );
