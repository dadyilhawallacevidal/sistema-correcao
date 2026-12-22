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
    process.stdout.write('PASSO 1\n');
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
    process.stdout.write('PASSO 2\n');
    const png = new Uint8Array(24);
    png.set([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]);
    process.stdout.write('PASSO 3\n');
    new DataView(png.buffer).setUint32(16, 2480);
    process.stdout.write('PASSO 4\n');
    new DataView(png.buffer).setUint32(20, 3508);
    process.stdout.write('PASSO 5\n');
    await lastValueFrom(service.enviarMaster(criado.id, new File([png], 'master.png')));
    process.stdout.write('PASSO 6\n');

    const fixture = await renderizar(TemplateDetalheComponent, { id: criado.id });
    const tela = fixture.nativeElement as HTMLElement;
    const confirmar = async () => {
      TestBed.inject(DialogoService).atual()!.responder(true);
    process.stdout.write('PASSO 7\n');
      await atualizar(fixture);
    process.stdout.write('PASSO 8\n');
    };
    expect(textoDe(fixture)).toContain('Nenhuma versão');
    process.stdout.write('PASSO 9\n');

    vi.useFakeTimers();
    process.stdout.write('PASSO 10\n');
    try {
      const motivo = elemento<HTMLTextAreaElement>(fixture, '#campo-motivo');
      motivo.value = 'Primeira extração';
    process.stdout.write('PASSO 11\n');
      motivo.dispatchEvent(new Event('input'));
    process.stdout.write('PASSO 12\n');
      botao(tela, 'Extrair layout').click();
    process.stdout.write('PASSO 13\n');
      fixture.detectChanges();
    process.stdout.write('PASSO 14\n');
      await vi.advanceTimersByTimeAsync(0);
    process.stdout.write('PASSO 15\n');
      fixture.detectChanges();
    process.stdout.write('PASSO 16\n');
      expect(textoDe(fixture)).toContain('Extração em andamento');
    process.stdout.write('PASSO 17\n');
      await vi.advanceTimersByTimeAsync(10_000);
    process.stdout.write('PASSO 18\n');
      fixture.detectChanges();
    process.stdout.write('PASSO 19\n');
    } finally {
      // Timers agendados pelo Angular enquanto falsos precisam rodar, senão `whenStable` trava.
      await vi.runOnlyPendingTimersAsync();
    process.stdout.write('PASSO 20\n');
      vi.useRealTimers();
    process.stdout.write('PASSO 21\n');
    }
    await atualizar(fixture);
    process.stdout.write('PASSO 22\n');
    expect(textoDe(fixture)).toContain('Versão 1: pré-visualização');
    process.stdout.write('PASSO 23\n');
    expect(textoDe(fixture)).toContain('Confere com o cadastro');
    process.stdout.write('PASSO 24\n');

    botao(tela, 'Publicar').click();
    process.stdout.write('PASSO 25\n');
    await confirmar();
    process.stdout.write('PASSO 26\n');
    expect(textoDe(fixture)).toContain('Publicada');
    process.stdout.write('PASSO 27\n');

    fixture.componentRef.setInput('aba', 'situacao');
    process.stdout.write('PASSO 28\n');
    await atualizar(fixture);
    process.stdout.write('PASSO 29\n');
    botao(tela, 'Ativar').click();
    process.stdout.write('PASSO 30\n');
    await confirmar();
    process.stdout.write('PASSO 31\n');
    expect((await firstValueFrom(service.detalhar(criado.id))).situacao).toBe('Ativo');
    process.stdout.write('PASSO 32\n');

    fixture.componentRef.setInput('aba', 'calibracao');
    process.stdout.write('PASSO 33\n');
    await atualizar(fixture);
    process.stdout.write('PASSO 34\n');
    const limiar = elemento<HTMLInputElement>(fixture, '#campo-limiarMarcada');
    limiar.value = '0.55';
    process.stdout.write('PASSO 35\n');
    limiar.dispatchEvent(new Event('input'));
    process.stdout.write('PASSO 36\n');
    botao(tela, 'Salvar calibração').click();
    process.stdout.write('PASSO 37\n');
    await atualizar(fixture);
    process.stdout.write('PASSO 38\n');
    expect(textoDe(fixture)).toContain('Calibração (versão 1)');
    process.stdout.write('PASSO 39\n');
    expect(textoDe(fixture)).toContain('Em vigor: 0,55.');
    process.stdout.write('PASSO 40\n');
  });
});
