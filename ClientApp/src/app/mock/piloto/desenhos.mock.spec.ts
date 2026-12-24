import { TestBed } from '@angular/core/testing';
import { firstValueFrom, lastValueFrom } from 'rxjs';
import { DesenhoService } from '@features/templates/desenho/services/desenho.service';
import { EditorDesenho } from '@features/templates/desenho/estado/editor-desenho';
import { PALETA } from '@features/templates/desenho/utils/elementos';
import { DocumentoDesenho } from '@features/templates/models/desenho.model';
import { TemplatesService } from '@features/templates/services/templates.service';
import { JobService } from '@shared/services/job.service';
import { GESTOR, LEITOR, MARINA, configurarComMock, entrar } from '../../../testing/apoio';
import { IDS } from '../mock-dados';
import { IDS_PILOTO } from './base';
import { errosDeEsquema } from './problemas-desenho.mock';

const id = IDS_PILOTO.templateDesenhado;
/** Só a assinatura e o IHDR: é o que o mock lê do PNG. */
function pngFalso(largura: number, altura: number): File {
  const bytes = new Uint8Array(24);
  bytes.set([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]);
  new DataView(bytes.buffer).setUint32(16, largura);
  new DataView(bytes.buffer).setUint32(20, altura);
  return new File([bytes], 'master.png', { type: 'image/png' });
}

const item = (chave: string) => PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;

/** Só os componentes obrigatórios e o quadro de flags, como no cenário US1.3. */
function documentoValido(
  perfilFlags = ['ausente', 'deficiente', 'abandono', 'transferido'],
): DocumentoDesenho {
  const editor = new EditorDesenho();
  editor.cartao.set({ qtdQuestoes: 40, qtdAlternativas: 4 });
  editor.perfil.set({ flags: perfilFlags, letrasCodigo: '', porLinha: 5 });
  for (const chave of ['qr', 'nome', 'matricula', 'turma', 'unidade', 'grade', 'flags']) {
    editor.inserir(item(chave));
  }
  return editor.documento();
}

describe('drawing mock', () => {
  let desenhos: DesenhoService;
  let templates: TemplatesService;

  beforeEach(async () => {
    configurarComMock();
    await entrar(GESTOR);
    desenhos = TestBed.inject(DesenhoService);
    templates = TestBed.inject(TemplatesService);
  });

  const obter = (t = id) => firstValueFrom(desenhos.obter(t));
  const salvar = (documento: DocumentoDesenho, revisao: number, t = id) =>
    firstValueFrom(desenhos.salvar(t, { revisao, documento }));

  async function terminar(jobId: string): Promise<string> {
    const jobs = TestBed.inject(JobService);
    let job = await firstValueFrom(jobs.obter(jobId));
    for (let i = 0; i < 5 && job.estado === 'Processando'; i++) {
      job = await firstValueFrom(jobs.obter(jobId));
    }
    return job.estado;
  }

  it('reports too many components and too much text with their own messages', () => {
    const linha = (n: number) => ({
      ...{ id: `l${n}`, tipo: 'Linha' as const, x: 100, y: 100 },
      ...{ comprimento: 100, orientacao: 'horizontal' as const, espessura: 4 },
    });
    const texto = (n: number) => ({
      ...{ id: `t${n}`, tipo: 'Texto' as const, x: 100, y: 100, largura: 500, altura: 100 },
      ...{ texto: 'a'.repeat(2000), tamanhoFonte: 10 },
      ...{ negrito: false, alinhamento: 'esquerda' as const },
    });
    const erros = (elementos: DocumentoDesenho['elementos']) =>
      errosDeEsquema({ ...documentoValido(), elementos })['documento.elementos'];
    const linhas = Array.from({ length: 201 }, (_, n) => linha(n));
    const textos = Array.from({ length: 11 }, (_, n) => texto(n));
    expect(erros(linhas)).toEqual(['Use no máximo 200 componentes.']);
    expect(erros(textos)).toEqual(['O texto do cartão passa de 20 000 caracteres.']);
    expect(erros([...linhas, ...textos])).toEqual([
      'Use no máximo 200 componentes.',
      'O texto do cartão passa de 20 000 caracteres.',
    ]);
    expect(erros([linha(0)])).toBeUndefined();
  });

  it('starts empty with the profile of a drawn template', async () => {
    const d = await obter();
    expect(d).toMatchObject({ revisao: 0, atualizadoEm: null, problemas: [] });
    expect(d.documento.elementos).toEqual([]);
    expect(d.perfil).toEqual({
      flags: ['ausente', 'deficiente', 'abandono', 'transferido'],
      letrasCodigo: '',
      porLinha: 5,
    });
    expect(d.logos).toEqual({ cliente: false, empresa: false });
  });

  it('saves a draft with problems and rejects a stale revision and an invalid schema', async () => {
    const documento = documentoValido();
    const incompleto = { ...documento, elementos: documento.elementos.slice(0, 1) };
    const salvo = await salvar(incompleto, 0);
    expect(salvo.revisao).toBe(1);
    expect(salvo.problemas.map((p) => p.codigo)).toContain('componente-obrigatorio');
    await expect(salvar(documento, 0)).rejects.toMatchObject({
      status: 409,
      error: { codigo: 'conflito' },
    });
    await expect(
      salvar({ ...documento, bolha: { raio: 50, espessura: 3 } }, 1),
    ).rejects.toMatchObject({
      status: 400,
      error: { errors: { 'documento.bolha.raio': expect.anything() } },
    });
  });

  it('does not publish a version with a weak alignment', async () => {
    await salvar(documentoValido(), 0);
    const aceito = await firstValueFrom(
      desenhos.renderizar(id, { revisao: 1, motivo: 'Sem estrutura' }),
    );
    expect(await terminar(aceito.jobId)).toBe('Concluido');
    const layout = await firstValueFrom(templates.layout(id, aceito.versao));
    expect(layout.avisos.map((a) => a.codigo)).toContain('alinhamento-fraco');
    const [resumo] = await firstValueFrom(templates.layouts(id));
    expect(resumo.bloqueios).toEqual(['alinhamento-fraco']);
    expect(layout.avisos.find((a) => a.codigo === 'alinhamento-fraco')?.bloqueante).toBe(true);
    await expect(firstValueFrom(templates.publicarLayout(id, aceito.versao))).rejects.toMatchObject(
      { status: 409, error: { codigo: 'alinhamento-fraco' } },
    );
    expect(await firstValueFrom(templates.detalhar(id))).toMatchObject({ temMaster: false });
  });

  it('does not count an element that prints nothing as structure for the alignment', async () => {
    const documento = documentoValido();
    const vazia = {
      ...{ id: 'caixa', tipo: 'CaixaDeTexto' as const, x: 1800, y: 700, largura: 400, altura: 80 },
      ...{ espessura: 0, texto: '  ', tamanhoFonte: 10 },
      ...{ negrito: false, alinhamento: 'esquerda' as const },
    };
    await salvar({ ...documento, elementos: [...documento.elementos, vazia] }, 0);
    const aceito = await firstValueFrom(
      desenhos.renderizar(id, { revisao: 1, motivo: 'Caixa vazia' }),
    );
    await terminar(aceito.jobId);
    const layout = await firstValueFrom(templates.layout(id, aceito.versao));
    expect(layout.avisos.map((a) => a.codigo)).toContain('alinhamento-fraco');
  });

  it('accepts the mandatory components without problems and renders, then publishes', async () => {
    const documento = documentoValido();
    const linha = {
      ...{ id: 'linha', tipo: 'Linha' as const, x: 200, y: 800 },
      ...{ comprimento: 2000, orientacao: 'horizontal' as const, espessura: 4 },
    };
    const salvo = await salvar({ ...documento, elementos: [...documento.elementos, linha] }, 0);
    expect(salvo.problemas).toEqual([]);
    expect((await obter()).documento).toEqual(salvo.documento);
    const png = await firstValueFrom(desenhos.previa(id));
    expect(png.type).toBe('image/png');

    const aceito = await firstValueFrom(
      desenhos.renderizar(id, { revisao: 1, motivo: 'Primeira geração' }),
    );
    await expect(
      firstValueFrom(desenhos.renderizar(id, { revisao: 1, motivo: 'Outra' })),
    ).rejects.toMatchObject({ status: 409 });
    expect(await terminar(aceito.jobId)).toBe('Concluido');

    const layout = await firstValueFrom(templates.layout(id, aceito.versao));
    expect(layout).toMatchObject({ origem: 'Desenho', situacao: 'Rascunho', qtdQuestoes: 40 });
    expect(layout.avisos).toEqual([]);
    expect(layout.posicoes?.map((p) => p.campo).sort()).toEqual([
      'Matricula',
      'Nome',
      'Qr',
      'Turma',
      'Unidade',
    ]);
    await firstValueFrom(templates.publicarLayout(id, aceito.versao));
    const t = await firstValueFrom(templates.detalhar(id));
    expect(t).toMatchObject({ temMaster: true, temDesenho: true });
    expect((await firstValueFrom(templates.master(id))).type).toBe('image/png');
  });

  it('refuses to render a drawing with problems, naming each element', async () => {
    const documento = documentoValido(['ausente']);
    await salvar(documento, 0);
    await expect(
      firstValueFrom(desenhos.renderizar(id, { revisao: 1, motivo: 'Teste' })),
    ).rejects.toMatchObject({
      status: 409,
      error: { errors: { documento: expect.anything() } },
    });
    await expect(
      firstValueFrom(desenhos.renderizar(id, { revisao: 1, motivo: 'ab' })),
    ).rejects.toMatchObject({ status: 400 });
  });

  it('points at the elements that break the geometry rules', async () => {
    const documento = documentoValido();
    const elementos = documento.elementos.map((e) =>
      e.id === 'flags' ? { ...e, x: 200, y: 200 } : e,
    );
    const logo = {
      id: 'logo',
      tipo: 'Logo' as const,
      dono: 'Cliente' as const,
      x: 1800,
      y: 900,
      largura: 300,
      altura: 150,
    };
    const salvo = await salvar({ ...documento, elementos: [...elementos, logo] }, 0);
    expect(salvo.problemas).toEqual(
      expect.arrayContaining([
        expect.objectContaining({ codigo: 'regiao-do-qr', elementoId: 'flags' }),
        expect.objectContaining({ codigo: 'logo-indisponivel', elementoId: 'logo' }),
      ]),
    );
  });

  it('copies another drawing or converts the published layout, marking it as imported', async () => {
    const convertido = await firstValueFrom(
      desenhos.importarDe(id, IDS_PILOTO.template44, { revisao: 0 }),
    );
    expect(convertido).toMatchObject({
      revisao: 1,
      importado: true,
      importadoDe: { codigoQr: 34 },
    });
    expect(convertido.documento.elementos.map((e) => e.tipo)).toContain('GradeDeQuestoes');
    const proprio = await firstValueFrom(desenhos.importarDe(id, id, { revisao: 1 }));
    expect(proprio.revisao).toBe(2);
    await expect(
      firstValueFrom(
        desenhos.importarDe(id, '0193f5a0-0000-7000-a000-000000002002', { revisao: 2 }),
      ),
    ).rejects.toMatchObject({ status: 409 });
  });

  it('applies the origin and permission rules', async () => {
    const documento = documentoValido();
    await expect(salvar(documento, 0, IDS_PILOTO.template44)).rejects.toMatchObject({
      status: 409,
    });
    await expect(
      firstValueFrom(templates.extrair(id, { motivo: 'Extrair' })),
    ).rejects.toMatchObject({ status: 409 });
    await entrar('pedro.albuquerque@inove.exemplo', IDS.manaus);
    expect((await obter()).revisao).toBe(0);
    await expect(salvar(documento, 0)).rejects.toMatchObject({ status: 403 });
    await entrar(LEITOR);
    await expect(obter()).rejects.toMatchObject({ status: 403 });
    await entrar(MARINA, IDS.seducpa);
    await expect(obter()).rejects.toMatchObject({ status: 404 });
  });

  it('gives a new drawn template zero code letters and keeps quantities when locked', async () => {
    const criado = await firstValueFrom(
      templates.criar({
        tipo: 'Prova',
        codigoQr: 71,
        nome: 'Desenhado novo',
        qtdQuestoes: 20,
        qtdAlternativas: 4,
        origemMaster: 'Desenho',
      }),
    );
    expect(criado).toMatchObject({
      origemMaster: 'Desenho',
      qtdCodigoDeficiencia: 0,
      qtdFlags: null,
    });
    await expect(
      firstValueFrom(
        templates.atualizar(IDS_PILOTO.template44, {
          tipo: 'Prova',
          codigoQr: 34,
          nome: 'Objetiva 44',
          qtdQuestoes: 44,
          qtdAlternativas: 4,
          versaoTxt: '1.2',
          qtdFlags: 2,
        }),
      ),
    ).rejects.toMatchObject({ status: 409 });
  });

  /* ---------- versão 2: imagens, conferência e editar no sistema ---------- */

  const png = (largura = 600, altura = 300, nome = 'logo.png') => {
    const b = new Uint8Array(32);
    b.set([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]);
    new DataView(b.buffer).setUint32(16, largura);
    new DataView(b.buffer).setUint32(20, altura);
    return new File([b], nome, { type: 'image/png' });
  };
  const enviar = (arquivo: File, t = id) => firstValueFrom(desenhos.enviarImagem(t, arquivo));
  const imagemEm = (imagemId: string) => ({
    id: 'img',
    tipo: 'Imagem' as const,
    x: 1800,
    y: 600,
    largura: 400,
    altura: 200,
    imagemId,
    opacidade: 1,
    manterProporcao: true,
  });

  it('promotes a version 1 drawing and refuses other versions', async () => {
    const documento = documentoValido();
    const antigo = {
      ...documento,
      versaoEsquema: 1,
      elementos: [
        ...documento.elementos,
        {
          ...{ id: 't', tipo: 'Texto', x: 700, y: 40, largura: 900, altura: 120 },
          ...{ texto: 'Antigo', tamanhoFonte: 12, negrito: true, alinhamento: 'esquerda' },
        },
      ],
    } as unknown as DocumentoDesenho;
    const salvo = await salvar(antigo, 0);
    expect(salvo.documento.versaoEsquema).toBe(2);
    expect(salvo.documento.elementos.at(-1)).toMatchObject({
      familia: 'DejaVu Sans',
      negrito: true,
      italico: false,
      cor: '#000000',
    });
    await expect(
      salvar({ ...documento, versaoEsquema: 3 } as unknown as DocumentoDesenho, 1),
    ).rejects.toMatchObject({ status: 400 });
  });

  it('keeps images per template and refuses other types, sizes and the 21st', async () => {
    const enviada = await enviar(png(3000, 1500));
    expect(enviada).toMatchObject({ largura: 2480, altura: 1240, referenciada: false });
    await expect(
      enviar(new File(['GIF89a'], 'falso.png', { type: 'image/png' })),
    ).rejects.toMatchObject({ status: 415 });
    await expect(enviar(png(4001, 10))).rejects.toMatchObject({ status: 400 });
    for (let i = 1; i < 20; i++) await enviar(png());
    await expect(enviar(png())).rejects.toMatchObject({
      status: 400,
      error: { codigo: 'limite-imagens' },
    });
    await expect(enviar(png(), IDS_PILOTO.template44)).rejects.toMatchObject({ status: 409 });
    expect(await firstValueFrom(desenhos.imagens(id))).toHaveLength(20);
    expect((await firstValueFrom(desenhos.imagem(id, enviada.imagemId))).type).toBe('image/png');
  });

  it('refuses to delete an image in use and reports missing and excessive images', async () => {
    const { imagemId } = await enviar(png());
    const documento = documentoValido();
    const com = { ...documento, elementos: [...documento.elementos, imagemEm(imagemId)] };
    const salvo = await salvar(com, 0);
    expect(salvo.problemas).toEqual([]);
    await expect(firstValueFrom(desenhos.apagarImagem(id, imagemId))).rejects.toMatchObject({
      status: 409,
    });
    await salvar(documento, 1);
    await firstValueFrom(desenhos.apagarImagem(id, imagemId));
    const sem = await salvar(com, 2);
    expect(sem.problemas).toEqual([
      expect.objectContaining({ codigo: 'imagem-ausente', elementoId: 'img' }),
    ]);

    const grandes = await Promise.all(Array.from({ length: 5 }, () => enviar(png(2480, 2480))));
    const fundo = await salvar(
      {
        ...documento,
        pagina: { ...documento.pagina, fundo: { tipo: 'cor', cor: '#333333' } },
        elementos: [
          ...documento.elementos,
          ...grandes.map((g, i) => ({ ...imagemEm(g.imagemId), id: `g${i}` })),
        ],
      },
      3,
    );
    expect(fundo.problemas.map((p) => p.codigo)).toEqual(
      expect.arrayContaining(['imagens-excessivas', 'fundo-escuro']),
    );
  });

  it('blocks publishing on a failed check only with background, watermark or image', async () => {
    const { imagemId } = await enviar(png());
    const base = documentoValido();
    const linha = {
      ...{ id: 'linha', tipo: 'Linha' as const, x: 200, y: 800 },
      ...{ comprimento: 2000, orientacao: 'horizontal' as const, espessura: 4 },
    };
    await salvar({ ...base, elementos: [...base.elementos, linha, imagemEm(imagemId)] }, 0);
    const aceito = await firstValueFrom(
      desenhos.renderizar(id, { revisao: 1, motivo: 'Conferir bolhas' }),
    );
    await terminar(aceito.jobId);
    const layout = await firstValueFrom(templates.layout(id, aceito.versao));
    expect(layout.avisos).toEqual([
      expect.objectContaining({ codigo: 'bolha-nao-detectada', bloqueante: true }),
    ]);
    const [resumo] = await firstValueFrom(templates.layouts(id));
    expect(resumo.bloqueios).toEqual(['bolha-nao-detectada']);
    await expect(firstValueFrom(templates.publicarLayout(id, aceito.versao))).rejects.toMatchObject(
      { status: 409, error: { codigo: 'conferencia-reprovada' } },
    );
  });

  /** O template 33 da carga inicial: com master de arquivo, publicado e fora de uso. */
  async function deArquivo() {
    await firstValueFrom(templates.cargaInicial({}));
    const todos = await firstValueFrom(templates.listarTodos({ tipo: 'Prova' }));
    return todos.find((t) => t.codigoQr === 33)!.id;
  }

  it('brings a card sent as a file into the editor, with its content', async () => {
    const t = await deArquivo();
    const antes = await firstValueFrom(templates.detalhar(t));
    const r = await firstValueFrom(desenhos.importarDeArquivo(t, { revisao: 0 }));
    expect(r).toMatchObject({
      revisao: 1,
      importado: true,
      recuperados: { textos: 2, imagens: 1, linhas: 1, retangulos: 1 },
    });
    expect(r.documento.elementos.map((e) => e.id)).not.toContain('moldura');
    expect(r.problemas).toEqual([]);
    expect(await firstValueFrom(desenhos.imagens(t))).toEqual([
      expect.objectContaining({ referenciada: true }),
    ]);
    const depois = await firstValueFrom(templates.detalhar(t));
    expect(depois.origemMaster).toBe('Desenho');
    expect(depois.layoutPublicado).toEqual(antes.layoutPublicado);
    await expect(
      firstValueFrom(desenhos.importarDeArquivo(t, { revisao: 1 })),
    ).rejects.toMatchObject({ status: 409 });
  });

  it('brings only the geometry when the master changed after the version', async () => {
    const t = await deArquivo();
    await lastValueFrom(templates.enviarMaster(t, pngFalso(2480, 3508)));
    const r = await firstValueFrom(desenhos.importarDeArquivo(t, { revisao: 0 }));
    expect(r.recuperados).toBeNull();
    expect(r.avisos?.map((a) => a.codigo)).toEqual(['master-diferente']);
  });

  it('recovers the content when the master arrived after the initial load', async () => {
    await firstValueFrom(templates.cargaInicial({}));
    const todos = await firstValueFrom(templates.listarTodos({ tipo: 'Prova' }));
    const t = todos.find((x) => x.codigoQr === 37)!.id;
    await lastValueFrom(templates.enviarMaster(t, pngFalso(2480, 3508)));
    const r = await firstValueFrom(desenhos.importarDeArquivo(t, { revisao: 0 }));
    expect(r.avisos?.map((a) => a.codigo)).toEqual(['master-conferido']);
    expect(r.recuperados).not.toBeNull();
  });

  it('brings only the geometry when asked and refuses templates in use', async () => {
    const t = await deArquivo();
    const r = await firstValueFrom(
      desenhos.importarDeArquivo(t, { revisao: 0, recuperarConteudo: false }),
    );
    expect(r.recuperados).toBeNull();
    expect(r.documento.elementos.map((e) => e.id)).toEqual(
      expect.arrayContaining(['moldura', 'linha', 'grade', 'qr']),
    );
    await expect(
      firstValueFrom(desenhos.importarDeArquivo(IDS_PILOTO.template44, { revisao: 0 })),
    ).rejects.toMatchObject({ status: 409 });
  });

  it('copies the images with the drawing of another template', async () => {
    const t = await deArquivo();
    await firstValueFrom(desenhos.importarDeArquivo(t, { revisao: 0 }));
    const copia = await firstValueFrom(desenhos.importarDe(id, t, { revisao: 0 }));
    expect(copia.avisos).toEqual([]);
    expect(await firstValueFrom(desenhos.imagens(id))).toHaveLength(1);
    expect(copia.problemas.map((p) => p.codigo)).not.toContain('imagem-ausente');
  });
});
