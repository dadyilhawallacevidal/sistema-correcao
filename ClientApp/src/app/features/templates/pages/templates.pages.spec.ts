import {
  atualizar,
  botao,
  configurarComMock,
  elemento,
  entrar,
  GESTOR,
  renderizar,
  textoDe,
} from '../../../../testing/apoio';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { DialogoService } from '@shared/services/dialogo.service';
import { IDS } from '../../../mock/mock-dados';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { lastValueFrom, firstValueFrom, of } from 'rxjs';
import { JobService } from '@shared/services/job.service';
import { PreviaLayoutComponent } from '../components/previa-layout/previa-layout.component';
import { documentoDeDesenhoNovo } from '../desenho/estado/desenho-novo';
import { EditorDesenho, documentoVazio } from '../desenho/estado/editor-desenho';
import { DesenhoService } from '../desenho/services/desenho.service';
import { PALETA } from '../desenho/utils/elementos';
import { Elemento } from '../models/desenho.model';
import { TemplatesService } from '../services/templates.service';
import { TemplateDetalheComponent } from './template-detalhe/template-detalhe.component';
import { TemplateFormComponent } from './template-form/template-form.component';
import { TemplatesComponent } from './templates/templates.component';

const OPERADOR = 'pedro.albuquerque@inove.exemplo';
const id = IDS_PILOTO.template44;

describe('templates pages', () => {
  beforeEach(() => {
    configurarComMock();
    // jsdom não implementa URLs de Blob, usadas pelo visualizador.
    URL.createObjectURL = () => 'blob:teste';
    URL.revokeObjectURL = () => undefined;
  });

  it('lists the templates with scope and published layout', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TemplatesComponent);
    const texto = textoDe(fixture);
    expect(texto).toContain('Objetiva 44');
    expect(texto).toContain('v1');
    expect(texto).toContain('Cliente');
    expect(texto).toContain('+ Novo template');
    expect(texto).toContain('Carga inicial');
  });

  it('hides writing actions from an operator', async () => {
    await entrar(OPERADOR, IDS.manaus);
    const fixture = await renderizar(TemplatesComponent);
    expect(textoDe(fixture)).toContain('Objetiva 44');
    expect(textoDe(fixture)).not.toContain('Novo template');
    expect(textoDe(fixture)).not.toContain('Carga inicial');
  });

  it('runs the initial load and links the created templates', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TemplatesComponent);
    botao(fixture.nativeElement, 'Carga inicial').click();
    TestBed.inject(DialogoService).atual()!.responder(true);
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('6 criado(s), 1 ignorado(s).');
    expect(fixture.nativeElement.querySelectorAll('[data-teste="criados"] li')).toHaveLength(6);
  });

  it('renders the edit form locking a template in use', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TemplateFormComponent, { id });
    expect(textoDe(fixture)).toContain('só o nome pode mudar');
    expect(elemento<HTMLInputElement>(fixture, '#campo-codigoQr').disabled).toBe(true);
    expect(elemento<HTMLInputElement>(fixture, '#campo-nome').value).toBe('Objetiva 44');
    expect(elemento<HTMLSelectElement>(fixture, '#campo-origemMaster').disabled).toBe(true);
  });

  it('renders the layout tab with versions and preview', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TemplateDetalheComponent, { id });
    await atualizar(fixture);
    const texto = textoDe(fixture);
    expect(texto).toContain('34 · Objetiva 44');
    expect(texto).toContain('Carga inicial');
    expect(texto).toContain('Versão 1: pré-visualização');
    expect(texto).toContain('o master não pode ser trocado');
  });

  it('renders the calibration tab with the values in force', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TemplateDetalheComponent, { id, aba: 'calibracao' });
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Calibração (só padrões)');
    expect(textoDe(fixture)).toContain('Em vigor: 0,65.');
    expect(textoDe(fixture)).toContain('Em vigor: 128.');
  });

  it('renders the status tab explaining the blocks', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TemplateDetalheComponent, { id, aba: 'situacao' });
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Template em uso');
    expect(botao(fixture.nativeElement, 'Ativar').disabled).toBe(true);
    expect(botao(fixture.nativeElement, 'Arquivar').disabled).toBe(false);
  });

  /** Cartão de 20 questões, origem `Desenho`, com o que o desenho precisa para não ter problemas. */
  async function desenhado(extras: Elemento[] = [], codigoQr = 62) {
    const service = TestBed.inject(TemplatesService);
    const desenhos = TestBed.inject(DesenhoService);
    const criado = await firstValueFrom(
      service.criar({
        tipo: 'Prova',
        codigoQr,
        nome: 'Desenhado',
        qtdQuestoes: 20,
        qtdAlternativas: 4,
        origemMaster: 'Desenho',
      }),
    );
    const { perfil } = await firstValueFrom(desenhos.obter(criado.id));
    const editor = TestBed.runInInjectionContext(() => new EditorDesenho());
    editor.cartao.set({ qtdQuestoes: 20, qtdAlternativas: 4 });
    editor.perfil.set(perfil);
    const identificacao = documentoDeDesenhoNovo().elementos.filter(
      (e) => e.tipo === 'Qr' || e.tipo === 'CampoAluno',
    );
    editor.carregar({ ...documentoVazio(), elementos: [...identificacao, ...extras] });
    for (const item of PALETA.flatMap((g) => g.itens)) {
      if (item.chave === 'grade' || item.chave === 'flags') editor.inserir(item);
    }
    const documento = editor.documento();
    await firstValueFrom(desenhos.salvar(criado.id, { revisao: 0, documento }));
    return { criado, desenhos, service };
  }

  const linha: Elemento = {
    id: 'linha',
    tipo: 'Linha',
    x: 200,
    y: 800,
    comprimento: 2000,
    orientacao: 'horizontal',
    espessura: 4,
  };

  const assentador = (fixture: { detectChanges(): void }) => async () => {
    for (let i = 0; i < 5; i++) {
      await new Promise((resolver) => setTimeout(resolver));
      fixture.detectChanges();
    }
  };

  it('offers the editor instead of the upload and follows a render job after a reload', async () => {
    await entrar(GESTOR);
    const { criado, desenhos } = await desenhado([linha]);
    await firstValueFrom(
      desenhos.renderizar(criado.id, { revisao: 1, motivo: 'Primeira geração' }),
    );
    const lista = vi.spyOn(TestBed.inject(JobService), 'listar');

    vi.useFakeTimers();
    let fixture!: ComponentFixture<TemplateDetalheComponent>;
    try {
      fixture = TestBed.createComponent(TemplateDetalheComponent);
      fixture.componentRef.setInput('id', criado.id);
      fixture.detectChanges();
      await vi.advanceTimersByTimeAsync(0);
      fixture.detectChanges();
      expect(lista).toHaveBeenCalledWith(
        expect.objectContaining({ tipo: 'RenderizarDesenho', referenciaId: criado.id }),
      );
      await vi.advanceTimersByTimeAsync(10_000);
      fixture.detectChanges();
    } finally {
      await vi.runOnlyPendingTimersAsync();
      vi.useRealTimers();
    }
    await atualizar(fixture);
    const tela = fixture.nativeElement as HTMLElement;
    expect(tela.querySelector('app-master-envio')).toBeNull();
    expect(tela.querySelector('app-extracao-layout')).toBeNull();
    const abrir = [...tela.querySelectorAll('a')].find(
      (a) => a.textContent!.trim() === 'Abrir editor',
    );
    expect(abrir?.getAttribute('href')).toBe(`/templates/${criado.id}/desenho`);
    expect(textoDe(fixture)).toContain('cartão desenhado');
    expect(elemento(fixture, 'app-versoes-layout tbody').textContent).toContain('Desenho');
    expect(textoDe(fixture)).not.toContain('Re-extrair');
    expect(elemento(fixture, '[data-teste="origem"]').textContent).toBe('Desenho');
    expect(botao(tela, 'Publicar').disabled).toBe(false);
  });

  it('offers "Editar no sistema" only for a published file card out of use', async () => {
    await entrar(GESTOR);
    const templates = TestBed.inject(TemplatesService);
    await firstValueFrom(templates.cargaInicial({}));
    const todos = await firstValueFrom(templates.listarTodos({ tipo: 'Prova' }));
    const abrir = async (templateId: string) => {
      const fixture = await renderizar(TemplateDetalheComponent, { id: templateId });
      await atualizar(fixture);
      return fixture;
    };
    const livre = await abrir(todos.find((t) => t.codigoQr === 33)!.id);
    expect(botao(livre.nativeElement, 'Editar no sistema')).toBeTruthy();
    const emUso = await abrir(id);
    expect(textoDe(emUso)).not.toContain('Editar no sistema');
  });

  it('keeps the upload screen for a template that receives the master by file', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TemplateDetalheComponent, { id });
    await atualizar(fixture);
    const tela = fixture.nativeElement as HTMLElement;
    expect(tela.querySelector('app-master-envio')).not.toBeNull();
    expect(tela.querySelector('app-desenho-do-cartao')).toBeNull();
  });

  /** Renderiza o desenho salvo e espera o job do mock terminar. */
  async function gerar(templateId: string, revisao: number, motivo: string) {
    const desenhos = TestBed.inject(DesenhoService);
    const { jobId } = await firstValueFrom(desenhos.renderizar(templateId, { revisao, motivo }));
    const jobs = TestBed.inject(JobService);
    vi.useFakeTimers();
    try {
      const fim = lastValueFrom(jobs.acompanhar(jobId));
      await vi.advanceTimersByTimeAsync(10_000);
      await fim;
    } finally {
      vi.useRealTimers();
    }
  }

  it('shows the warnings of a drawn version and does not publish a weak alignment', async () => {
    await entrar(GESTOR);
    const { criado, service } = await desenhado();
    await gerar(criado.id, 1, 'Sem estrutura');

    const fixture = await renderizar(TemplateDetalheComponent, { id: criado.id });
    await atualizar(fixture);
    const tela = fixture.nativeElement as HTMLElement;
    expect(textoDe(fixture)).toContain('Esta versão não pode ser publicada');
    expect(textoDe(fixture)).toContain('pouca estrutura para o alinhamento');
    expect(botao(tela, 'Publicar').disabled).toBe(true);
    await expect(firstValueFrom(service.publicarLayout(criado.id, 1))).rejects.toMatchObject({
      status: 409,
    });
  });

  it('does not publish a weak draft that is not the open version', async () => {
    await entrar(GESTOR);
    const { criado, desenhos } = await desenhado();
    await gerar(criado.id, 1, 'Sem estrutura');
    const { documento } = await firstValueFrom(desenhos.obter(criado.id));
    await firstValueFrom(
      desenhos.salvar(criado.id, {
        revisao: 1,
        documento: { ...documento, elementos: [...documento.elementos, linha] },
      }),
    );
    await gerar(criado.id, 2, 'Com linha');

    const fixture = await renderizar(TemplateDetalheComponent, { id: criado.id });
    await atualizar(fixture);
    expect(elemento(fixture, 'tr.selecionada td').textContent).toBe('v2');
    const botoes = [...(fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr')].map(
      (tr) => botao(tr as HTMLElement, 'Publicar'),
    );
    expect(botoes.map((b) => b.disabled)).toEqual([false, true]);
    expect(botoes[1].title).toBe('O alinhamento da leitura é fraco.');
  });

  it('marks an imported version and draws the marks of its own positions', async () => {
    await entrar(GESTOR);
    const service = TestBed.inject(TemplatesService);
    const versao = await firstValueFrom(service.layout(id, 1));
    const posicoes = [{ campo: 'Nome' as const, x: 10, y: 20, largura: 30, altura: 40 }];
    const fixture = await renderizar(PreviaLayoutComponent, {
      detalhe: { ...versao, origem: 'Desenho', importado: true, posicoes, avisos: [] },
      previa: new Blob(['x']),
      posicoes: [{ campo: 'Turma', x: 1, y: 1, largura: 1, altura: 1 }],
    });
    expect(elemento(fixture, '[data-teste="importado"]').textContent).toBe('Importado');
    expect(textoDe(fixture)).not.toContain('Círculos ignorados');
    const imagem = elemento<HTMLImageElement>(fixture, 'img');
    Object.defineProperty(imagem, 'naturalWidth', { value: 1240 });
    imagem.dispatchEvent(new Event('load'));
    await atualizar(fixture);
    const marcas = [...(fixture.nativeElement as HTMLElement).querySelectorAll('rect[data-id]')];
    expect(marcas.map((m) => m.getAttribute('data-id'))).toEqual(['qr', 'Nome']);
  });

  it('takes a new drawn template straight to the editor', async () => {
    await entrar(GESTOR);
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = await renderizar(TemplateFormComponent);
    const preencher = (campo: string, valor: string) => {
      const entrada = elemento<HTMLInputElement>(fixture, `#campo-${campo}`);
      entrada.value = valor;
      entrada.dispatchEvent(new Event('input'));
    };
    preencher('nome', 'Cartão do 5º ano');
    preencher('codigoQr', '63');
    preencher('qtdQuestoes', '40');
    expect(textoDe(fixture)).toContain('Vazio = padrão da versão (10).');
    const origem = elemento<HTMLSelectElement>(fixture, '#campo-origemMaster');
    origem.selectedIndex = 1;
    origem.dispatchEvent(new Event('change'));
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('em linhas de 5. Vazio = 0.');
    expect(textoDe(fixture)).not.toContain('padrão da versão (10)');
    expect(elemento<HTMLInputElement>(fixture, '#campo-qtdCodigoDeficiencia').value).toBe('0');
    botao(fixture.nativeElement, 'Salvar').click();
    await assentador(fixture)();
    const [rota] = navegar.mock.calls.at(-1)!;
    expect(rota).toEqual(['/templates', expect.any(String), 'desenho']);
    const criado = await firstValueFrom(
      TestBed.inject(TemplatesService).detalhar(rota[1] as string),
    );
    expect(criado).toMatchObject({
      origemMaster: 'Desenho',
      qtdCodigoDeficiencia: 0,
      qtdFlags: null,
    });
  });

  it('lets a published template that is not in use change only the name and the origin', async () => {
    await entrar(GESTOR);
    const { criado, service } = await desenhado([linha], 64);
    const detalhe = await firstValueFrom(service.detalhar(criado.id));
    vi.spyOn(service, 'detalhar').mockReturnValue(
      of({ ...detalhe, layoutPublicado: { id: 'v', versao: 1 } }),
    );
    const fixture = await renderizar(TemplateFormComponent, { id: criado.id });
    expect(textoDe(fixture)).toContain('só o nome e a origem do master podem mudar');
    expect(elemento<HTMLInputElement>(fixture, '#campo-qtdFlags').disabled).toBe(true);
    expect(elemento<HTMLSelectElement>(fixture, '#campo-origemMaster').disabled).toBe(false);
  });

  it('extracts, follows the job, publishes, activates and saves the calibration', async () => {
    await entrar(GESTOR);
    const service = TestBed.inject(TemplatesService);
    const criado = await firstValueFrom(
      service.criar({
        tipo: 'Prova',
        codigoQr: 61,
        nome: 'Cartão novo',
        qtdQuestoes: 20,
        qtdAlternativas: 4,
      }),
    );
    const png = new Uint8Array(24);
    png.set([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]);
    new DataView(png.buffer).setUint32(16, 2480);
    new DataView(png.buffer).setUint32(20, 3508);
    await lastValueFrom(service.enviarMaster(criado.id, new File([png], 'master.png')));

    const fixture = await renderizar(TemplateDetalheComponent, { id: criado.id });
    const tela = fixture.nativeElement as HTMLElement;
    // O toast de sucesso dura 6 s e seguraria `whenStable`: assenta a tela à mão.
    const assentar = async () => {
      for (let i = 0; i < 5; i++) {
        await new Promise((resolver) => setTimeout(resolver));
        fixture.detectChanges();
      }
    };
    const confirmar = async () => {
      TestBed.inject(DialogoService).atual()!.responder(true);
      await assentar();
    };
    expect(textoDe(fixture)).toContain('Nenhuma versão');

    vi.useFakeTimers();
    try {
      const motivo = elemento<HTMLTextAreaElement>(fixture, '#campo-motivo');
      motivo.value = 'Primeira extração';
      motivo.dispatchEvent(new Event('input'));
      botao(tela, 'Extrair layout').click();
      fixture.detectChanges();
      await vi.advanceTimersByTimeAsync(0);
      fixture.detectChanges();
      expect(textoDe(fixture)).toContain('Extração em andamento');
      await vi.advanceTimersByTimeAsync(10_000);
      fixture.detectChanges();
    } finally {
      // Timers agendados pelo Angular enquanto falsos precisam rodar, senão `whenStable` trava.
      await vi.runOnlyPendingTimersAsync();
      vi.useRealTimers();
    }
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Versão 1: pré-visualização');
    expect(textoDe(fixture)).toContain('Confere com o cadastro');

    botao(tela, 'Publicar').click();
    await confirmar();
    expect(textoDe(fixture)).toContain('Publicada');

    fixture.componentRef.setInput('aba', 'situacao');
    await assentar();
    botao(tela, 'Ativar').click();
    await confirmar();
    expect((await firstValueFrom(service.detalhar(criado.id))).situacao).toBe('Ativo');

    fixture.componentRef.setInput('aba', 'calibracao');
    await assentar();
    const limiar = elemento<HTMLInputElement>(fixture, '#campo-limiarMarcada');
    limiar.value = '0.55';
    limiar.dispatchEvent(new Event('input'));
    botao(tela, 'Salvar calibração').click();
    await assentar();
    expect(textoDe(fixture)).toContain('Calibração (versão 1)');
    expect(textoDe(fixture)).toContain('Em vigor: 0,55.');
  });
});
