import { TestBed } from '@angular/core/testing';
import { FormArray, FormControl, FormGroup } from '@angular/forms';
import { aplicarErrosServidor, mensagemErro } from '@shared/forms/erros';
import { DialogoService } from '@shared/services/dialogo.service';
import { atualizar, botao, elemento, renderizar } from '../../../../testing/apoio';
import { DynamicFormComponent } from '../dynamic-form';
import { DialogoComponent } from './dialogo.component';

describe('dialog asking for a text', () => {
  beforeEach(() => TestBed.configureTestingModule({}));

  it('only confirms within the limits and returns the trimmed text, or null on cancel', async () => {
    const fixture = await renderizar(DialogoComponent);
    const dialogos = TestBed.inject(DialogoService);
    const resposta = dialogos.pedirTexto('Descartar', 'Diga o motivo.');
    await atualizar(fixture);
    expect(botao(fixture.nativeElement, 'Confirmar').disabled).toBe(true);

    const campo = elemento<HTMLTextAreaElement>(fixture, 'textarea');
    campo.value = '  Página ilegível ';
    campo.dispatchEvent(new Event('input'));
    await atualizar(fixture);
    botao(fixture.nativeElement, 'Confirmar').click();
    expect(await resposta).toBe('Página ilegível');

    const outra = dialogos.pedirTexto('Descartar', 'Diga o motivo.');
    await atualizar(fixture);
    expect(elemento<HTMLTextAreaElement>(fixture, 'textarea').value).toBe('');
    botao(fixture.nativeElement, 'Cancelar').click();
    expect(await outra).toBeNull();
  });
});

describe('shared forms for module screens', () => {
  it('keeps numbers as numbers in the dynamic form', async () => {
    TestBed.configureTestingModule({});
    const formulario = new FormGroup({
      ano: new FormControl<number | null>(2027),
      obs: new FormControl(''),
    });
    const fixture = await renderizar(DynamicFormComponent, {
      formulario,
      campos: [
        { nome: 'ano', rotulo: 'Ano', tipo: 'number' },
        { nome: 'obs', rotulo: 'Observação', tipo: 'textarea' },
      ],
    });
    const ano = elemento<HTMLInputElement>(fixture, 'input[type=number]');
    ano.value = '2028';
    ano.dispatchEvent(new Event('input'));
    expect(formulario.value.ano).toBe(2028);
    expect(elemento(fixture, 'textarea')).toBeTruthy();
  });

  it('places the error of a list item on its control', () => {
    const form = new FormGroup({
      questoes: new FormArray([new FormGroup({ gabarito: new FormControl('E') })]),
    });
    const sobras = aplicarErrosServidor(form, {
      status: 400,
      codigo: 'validacao',
      title: '',
      errors: { 'questoes[0].gabarito': ['"E" é inválida.'] },
    });
    expect(sobras).toEqual([]);
    expect(mensagemErro(form.get('questoes.0.gabarito'))).toBe('"E" é inválida.');
  });
});
