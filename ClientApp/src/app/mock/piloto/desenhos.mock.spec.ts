import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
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
const item = (chave: string) => PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;

/** Só os componentes obrigatórios e o quadro de flags, como no cenário US1.3. */
function documentoValido(perfilFlags = ['ausente', 'deficiente', 'abandono', 'transferido']): DocumentoDesenho {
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
    await expect(
      firstValueFrom(templates.publicarLayout(id, aceito.versao)),
    ).rejects.toMatchObject({ status: 409, error: { codigo: 'alinhamento-fraco' } });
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
    expect(layout.posicoes?.map((p) => p.campo).sort()).toEqual(
      ['Matricula', 'Nome', 'Qr', 'Turma', 'Unidade'],
    );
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
    expect(criado).toMatchObject({ origemMaster: 'Desenho', qtdCodigoDeficiencia: 0, qtdFlags: null });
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
});
