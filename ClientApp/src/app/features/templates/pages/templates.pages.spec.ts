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
import { TestBed } from '@angular/core/testing';
import { DialogoService } from '@shared/services/dialogo.service';
import { IDS } from '../../../mock/mock-dados';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { lastValueFrom, firstValueFrom } from 'rxjs';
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
