import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { firstValueFrom, map, throwError } from 'rxjs';
import { DialogoService } from '@shared/services/dialogo.service';
import { JobService } from '@shared/services/job.service';
import {
  GESTOR,
  atualizar,
  botao,
  configurarComMock,
  elemento,
  entrar,
  renderizar,
  textoDe,
} from '../../../../../../testing/apoio';
import { IDS } from '../../../../../mock/mock-dados';
import { IDS_PILOTO } from '../../../../../mock/piloto/base';
import { Elemento } from '../../../models/desenho.model';
import { TemplatesService } from '../../../services/templates.service';
import { EditorDesenho } from '../../estado/editor-desenho';
import { documentoDeDesenhoNovo } from '../../estado/desenho-novo';
import { DesenhoService } from '../../services/desenho.service';
import { PALETA } from '../../utils/elementos';
import { EditorDesenhoComponent } from './editor-desenho.component';

const id = IDS_PILOTO.templateDesenhado;
const item = (chave: string) => PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;
const retangulo = item('retangulo');
const OPERADOR = 'pedro.albuquerque@inove.exemplo';

describe('EditorDesenhoComponent', () => {
  let fixture: ComponentFixture<EditorDesenhoComponent>;
  let editor: EditorDesenho;
  let tela: HTMLElement;
  let dialogos: DialogoService;

  beforeEach(() => {
    configurarComMock();
    // O `createObjectURL` do Node não lê o Blob do jsdom.
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:previa');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
  });

  afterEach(() => vi.restoreAllMocks());

  async function abrir(
    email = GESTOR,
    cliente?: string,
    antes: () => Promise<unknown> = async () => {},
  ) {
    await entrar(email, cliente);
    await antes();
    fixture = await renderizar(EditorDesenhoComponent, { id });
    await atualizar(fixture);
    editor = fixture.debugElement.injector.get(EditorDesenho);
    tela = fixture.nativeElement as HTMLElement;
    dialogos = TestBed.inject(DialogoService);
  }

  async function clicar(rotulo: string) {
    botao(tela, rotulo).click();
    await atualizar(fixture);
  }

  /** Depois de salvar há um toast com timer de 6 s: `whenStable` esperaria por ele. */
  async function assentar() {
    await new Promise((resolver) => setTimeout(resolver));
    fixture.detectChanges();
  }

  const gravado = () => firstValueFrom(TestBed.inject(DesenhoService).obter(id));

  /** Os componentes que um desenho sem problemas precisa ter neste template. */
  const OBRIGATORIOS = ['qr', 'nome', 'matricula', 'turma', 'unidade', 'grade', 'flags'];
  /** O que falta ao desenho novo, que já vem com a identificação e a estrutura. */
  const RESPOSTAS = ['grade', 'flags'];

  const tecla = (key: string, extra: KeyboardEventInit = {}) =>
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, ...extra }));

  it('shows the A4 page, the palette, the properties panel and the ruler', async () => {
    await abrir();
    expect(textoDe(fixture)).toContain('70 · Cartão desenhado (demonstração)');
    for (const seletor of [
      'app-paleta-componentes',
      'app-pagina-desenho svg',
      'app-painel-propriedades',
      'app-barra-editor',
      'app-lista-problemas',
    ]) {
      expect(elemento(fixture, seletor)).toBeTruthy();
    }
  });

  it('starts a new drawing with the identification and the structure, still unsaved', async () => {
    await abrir();
    expect(editor.documento().elementos.map((e) => e.id)).toEqual(
      documentoDeDesenhoNovo().elementos.map((e) => e.id),
    );
    expect(textoDe(fixture)).toContain('Sem rascunho salvo');
    // Sair sem tocar não perde nada.
    expect(fixture.componentInstance.podeSair()).toBe(true);
    expect((await gravado()).revisao).toBe(0);
    tecla('s', { ctrlKey: true });
    await assentar();
    expect((await gravado()).documento).toEqual(documentoDeDesenhoNovo());
    // Depois de salvo, o que foi apagado não volta.
    editor.excluir('moldura');
    tecla('s', { ctrlKey: true });
    await assentar();
    // Há um toast em andamento: `whenStable` esperaria por ele.
    fixture = TestBed.createComponent(EditorDesenhoComponent);
    fixture.componentRef.setInput('id', id);
    await assentar();
    await assentar();
    const reaberto = fixture.debugElement.injector.get(EditorDesenho).documento();
    expect(reaberto.elementos.map((e) => e.id)).not.toContain('moldura');
    expect(reaberto.elementos).toHaveLength(documentoDeDesenhoNovo().elementos.length - 1);
  });

  it('keeps the page blank for who cannot write', async () => {
    await abrir(OPERADOR, IDS.manaus);
    expect(editor.somenteLeitura()).toBe(true);
    expect(editor.documento().elementos).toEqual([]);
  });

  it('reports a deleted picture that redo brings back', async () => {
    await abrir();
    await assentar();
    editor.definirFundo({ tipo: 'imagem', imagemId: 'apagada', opacidade: 0.3 });
    editor.desfazer();
    await atualizar(fixture);
    expect(textoDe(fixture)).not.toContain('A imagem não existe mais');
    editor.refazer();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('A imagem não existe mais neste template.');
  });

  it('saves the draft and finds the components again when reopened', async () => {
    await abrir();
    const antes = editor.documento().elementos.length;
    editor.inserir(retangulo, { x: 1200, y: 3200 });
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Alterações não salvas');
    const enviado = editor.documento();
    botao(tela, 'Salvar rascunho').click();
    await assentar();
    expect(editor.alterado()).toBe(false);
    const salvo = await gravado();
    expect(salvo.documento.elementos).toHaveLength(antes + 1);
    expect(salvo.documento).toEqual(enviado);
    expect(textoDe(fixture)).toContain(`Salvo (revisão ${salvo.revisao})`);
  });

  it('keeps the local changes on a revision conflict and reloads on request', async () => {
    await abrir();
    const { revisao, documento } = await gravado();
    await firstValueFrom(TestBed.inject(DesenhoService).salvar(id, { revisao, documento }));
    editor.inserir(retangulo);
    await atualizar(fixture);
    await clicar('Salvar rascunho');
    expect(textoDe(fixture)).toContain('Outra pessoa salvou');
    expect(editor.alterado()).toBe(true);
    await clicar('Recarregar a versão salva');
    dialogos.atual()!.responder(true);
    await atualizar(fixture);
    await atualizar(fixture);
    expect(textoDe(fixture)).not.toContain('Outra pessoa salvou');
    expect(editor.alterado()).toBe(false);
  });

  it('asks before leaving with unsaved changes', async () => {
    await abrir();
    expect(fixture.componentInstance.podeSair()).toBe(true);
    editor.inserir(retangulo);
    const resposta = fixture.componentInstance.podeSair();
    expect(dialogos.atual()!.titulo).toBe('Sair sem salvar');
    dialogos.atual()!.responder(false);
    await expect(resposta).resolves.toBe(false);
    const fechar = new Event('beforeunload', { cancelable: true });
    window.dispatchEvent(fechar);
    expect(fechar.defaultPrevented).toBe(true);
  });

  it('handles the keyboard: move, duplicate, delete, undo and save', async () => {
    await abrir();
    editor.inserir(retangulo, { x: 1200, y: 3200 });
    const total = editor.documento().elementos.length;
    const x = editor.selecionado()!.x;
    tecla('ArrowRight');
    expect(editor.selecionado()!.x).toBeGreaterThan(x);
    tecla('d', { ctrlKey: true });
    expect(editor.documento().elementos).toHaveLength(total + 1);
    tecla('Delete');
    expect(editor.documento().elementos).toHaveLength(total);
    tecla('z', { ctrlKey: true });
    expect(editor.documento().elementos).toHaveLength(total + 1);
    tecla('s', { ctrlKey: true });
    await assentar();
    expect(editor.alterado()).toBe(false);
  });

  it('undoes a held arrow key as a single step', async () => {
    await abrir();
    editor.inserir(retangulo, { x: 1200, y: 3000 });
    const inicio = editor.documento();
    tecla('ArrowRight');
    for (let i = 0; i < 5; i++) tecla('ArrowRight', { repeat: true });
    const fim = editor.documento();
    expect(editor.selecionado()!.x).toBeGreaterThan(1250);
    // Soltar e apertar de novo abre outro passo.
    tecla('ArrowDown');
    tecla('z', { ctrlKey: true });
    expect(editor.documento()).toBe(fim);
    tecla('z', { ctrlKey: true });
    expect(editor.documento()).toBe(inicio);
    // Repetição sem movimento anterior no histórico não engole o passo de antes.
    tecla('ArrowRight', { repeat: true });
    tecla('z', { ctrlKey: true });
    expect(editor.documento()).toBe(inicio);
  });

  /** O acompanhamento do job é por polling: o relógio é do teste. */
  async function comTimersFalsos(cenario: () => Promise<void>) {
    vi.useFakeTimers();
    try {
      await cenario();
    } finally {
      // Timers agendados pelo Angular enquanto falsos precisam rodar, senão `whenStable` trava.
      await vi.runOnlyPendingTimersAsync();
      vi.useRealTimers();
    }
    await atualizar(fixture);
  }

  async function passar(ms: number) {
    await vi.advanceTimersByTimeAsync(ms);
    fixture.detectChanges();
  }

  /** Monta um desenho sem problemas e manda salvar e renderizar pela tela, até o job acabar. */
  async function renderizarPelaTela(motivo: string, aoPedir: () => void = () => undefined) {
    for (const chave of RESPOSTAS) editor.inserir(item(chave));
    await atualizar(fixture);
    await comTimersFalsos(async () => {
      botao(tela, 'Renderizar e extrair').click();
      expect(dialogos.atual()!.mensagem).toContain('será salvo antes');
      dialogos.atual()!.responder(true, motivo);
      await passar(0);
      aoPedir();
      await passar(10_000);
    });
  }

  it('saves, renders, follows the job and opens the preview of the new version', async () => {
    await abrir();
    await renderizarPelaTela('Primeiro cartão', () => {
      expect(editor.alterado()).toBe(false);
      expect(textoDe(fixture)).toContain('Gerando…');
    });
    expect(textoDe(fixture)).toContain('Versão 1 gerada em rascunho.');
    await clicar('Ver prévia da versão 1');
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Versão 1: pré-visualização');
  });

  it('shows a failure to load and opens the editor on a new attempt', async () => {
    vi.spyOn(TestBed.inject(TemplatesService), 'detalhar').mockReturnValueOnce(
      throwError(() => new HttpErrorResponse({ status: 500, error: { title: 'Falha ao abrir.' } })),
    );
    await abrir();
    expect(textoDe(fixture)).toContain('Falha ao abrir.');
    expect(textoDe(fixture)).not.toContain('Carregando o desenho');
    await clicar('Tentar novamente');
    expect(textoDe(fixture)).not.toContain('Falha ao abrir.');
    expect(elemento(fixture, 'app-pagina-desenho svg')).toBeTruthy();
  });

  it('shows the version the server accepted, even if a newer one is listed', async () => {
    await abrir();
    const templates = TestBed.inject(TemplatesService);
    const lista = vi.spyOn(templates, 'layouts');
    const detalhe = vi.spyOn(templates, 'layout');
    await renderizarPelaTela('Primeiro cartão');
    expect(detalhe).toHaveBeenCalledWith(id, 1);
    expect(lista).not.toHaveBeenCalled();
    expect(textoDe(fixture)).toContain('Versão 1 gerada em rascunho.');
  });

  it('blocks a new render again while a failed job is reprocessed', async () => {
    await abrir();
    await renderizarPelaTela('Motivo para falhar');
    expect(textoDe(fixture)).toContain('Não foi possível gravar o master.');
    expect(botao(tela, 'Renderizar e extrair').disabled).toBe(false);
    await comTimersFalsos(async () => {
      botao(tela, 'Reprocessar').click();
      await passar(0);
      expect(botao(tela, 'Gerando…').disabled).toBe(true);
      await passar(10_000);
    });
    expect(botao(tela, 'Renderizar e extrair').disabled).toBe(false);
    expect(textoDe(fixture)).toContain('Versão 1 gerada em rascunho.');
  });

  it('warns about the limits of components and text before the server refuses', async () => {
    await abrir();
    const linha = (n: number): Elemento => ({
      ...{ id: `l${n}`, tipo: 'Linha', x: 100, y: 100 },
      ...{ comprimento: 100, orientacao: 'horizontal', espessura: 4 },
    });
    const elementos = Array.from({ length: 200 }, (_, n) => linha(n));
    editor.carregar({ ...editor.documento(), elementos });
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('limite de 200 componentes');
    expect(editor.inserir(retangulo)).toBeNull();
    editor.excluir('l0');
    await atualizar(fixture);
    expect(textoDe(fixture)).not.toContain('limite de 200 componentes');

    editor.carregar({ ...editor.documento(), elementos: [] });
    for (let n = 0; n < 10; n++) {
      const texto = editor.inserir(item('texto'))!;
      editor.atualizar(texto, { texto: 'a'.repeat(2000) } as Partial<Elemento>);
    }
    await atualizar(fixture);
    expect(textoDe(fixture)).not.toContain('O texto do cartão passa de');
    editor.inserir(item('texto'));
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('O texto do cartão passa de 20 000 caracteres');
  });

  it('names the component of each error of an invalid draft', async () => {
    await abrir();
    editor.inserir(retangulo, { x: 1200, y: 3200 });
    editor.inserir(item('grade'));
    editor.atualizar('grade', { passoColuna: 0 } as Partial<Elemento>);
    await atualizar(fixture);
    await clicar('Salvar rascunho');
    const alerta = tela.querySelector('[role=alert]')!;
    expect([...alerta.querySelectorAll('div')].map((d) => d.textContent!.trim())).toEqual([
      'Um ou mais campos são inválidos.',
      'Grade 1–40: Use um inteiro a partir de 1.',
    ]);
    expect(editor.alterado()).toBe(true);
  });

  it('names the component of each problem that stops the render', async () => {
    await abrir();
    editor.excluir('nome');
    editor.inserir(item('grade'));
    editor.atualizar('grade', { alternativas: 5 } as Partial<Elemento>);
    await atualizar(fixture);
    botao(tela, 'Renderizar e extrair').click();
    dialogos.atual()!.responder(true, 'Com problemas');
    await assentar();
    await assentar();
    const linhas = [...tela.querySelectorAll('[role=alert] div')].map((d) => d.textContent!.trim());
    expect(linhas[0]).toBe('O desenho tem problemas.');
    expect(linhas).toContain('Grade 1–40: O cadastro tem 4 alternativas.');
    // O que vale para o desenho inteiro vem sem o nome de um componente.
    expect(linhas).toContain('O desenho precisa de um campo Nome.');
    expect(botao(tela, 'Renderizar e extrair').disabled).toBe(false);
  });

  it('follows again a job started before the page was loaded', async () => {
    const desenhos = () => TestBed.inject(DesenhoService);
    await entrar(GESTOR);
    const preparo = TestBed.runInInjectionContext(() => new EditorDesenho());
    preparo.cartao.set({ qtdQuestoes: 40, qtdAlternativas: 4 });
    preparo.perfil.set((await gravado()).perfil);
    for (const chave of OBRIGATORIOS) preparo.inserir(item(chave));
    const documento = preparo.documento();
    await firstValueFrom(desenhos().salvar(id, { revisao: 0, documento }));
    await firstValueFrom(desenhos().renderizar(id, { revisao: 1, motivo: 'Antes de recarregar' }));
    const lista = vi.spyOn(TestBed.inject(TemplatesService), 'layouts');

    await comTimersFalsos(async () => {
      fixture = TestBed.createComponent(EditorDesenhoComponent);
      fixture.componentRef.setInput('id', id);
      tela = fixture.nativeElement as HTMLElement;
      await passar(0);
      expect(botao(tela, 'Gerando…').disabled).toBe(true);
      await passar(10_000);
    });
    expect(lista).toHaveBeenCalledWith(id);
    expect(textoDe(fixture)).toContain('Versão 1 gerada em rascunho.');
    expect(botao(tela, 'Renderizar e extrair').disabled).toBe(false);
  });

  it('shows a failed job, without a version and ready for a new attempt', async () => {
    await abrir();
    await renderizarPelaTela('Motivo para falhar');
    expect(textoDe(fixture)).toContain('Não foi possível gravar o master.');
    expect(textoDe(fixture)).not.toContain('gerada em rascunho');
    expect(botao(tela, 'Renderizar e extrair').disabled).toBe(false);
  });

  it('keeps the notices out of the grid while there is nothing to say', async () => {
    await abrir();
    expect(elemento(fixture, 'app-avisos-editor').matches(':empty')).toBe(true);
  });

  it('saves but does not render a template in use', async () => {
    const templates = TestBed.inject(TemplatesService);
    const detalhar = templates.detalhar.bind(templates);
    vi.spyOn(templates, 'detalhar').mockImplementation((t) =>
      detalhar(t).pipe(map((detalhe) => ({ ...detalhe, emUso: true }))),
    );
    await abrir();
    expect(textoDe(fixture)).toContain('Template em uso');
    expect(editor.somenteLeitura()).toBe(false);
    editor.inserir(retangulo);
    await atualizar(fixture);
    expect(botao(tela, 'Salvar rascunho').disabled).toBe(false);
    expect(botao(tela, 'Renderizar e extrair').disabled).toBe(true);
  });

  it('marks a drawing copied from a published layout as imported', async () => {
    await abrir();
    expect(tela.querySelector('[data-teste=importado]')).toBeNull();
    await clicar('Partir de um template');
    await atualizar(fixture);
    tela.querySelector<HTMLButtonElement>('button[data-origem="34"]')!.click();
    await assentar();
    const selo = tela.querySelector('[data-teste=importado]')!;
    expect(selo.textContent!.replace(/\s+/g, ' ').trim()).toContain('Importado de 34 ·');
    expect(tela.querySelector('app-partir-de-template')).toBeNull();
    expect(editor.alterado()).toBe(false);
    expect(editor.documento().elementos.length).toBeGreaterThan(0);
  });

  it('opens read only for the operator', async () => {
    await abrir(OPERADOR, IDS.manaus);
    expect(textoDe(fixture)).toContain('Somente leitura');
    expect(editor.somenteLeitura()).toBe(true);
    const rotulos = [...tela.querySelectorAll('app-barra-editor button')].map((b) =>
      b.textContent!.trim(),
    );
    expect(rotulos).toContain('Ver prévia');
    expect(rotulos).not.toContain('Salvar rascunho');
    expect(rotulos).not.toContain('Renderizar e extrair');
  });
});
