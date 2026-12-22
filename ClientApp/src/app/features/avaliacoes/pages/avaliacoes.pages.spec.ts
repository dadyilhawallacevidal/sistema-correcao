import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { DialogoService } from '@shared/services/dialogo.service';
import {
  GESTOR,
  LEITOR,
  atualizar,
  botao,
  configurarComMock,
  elemento,
  entrar,
  renderizar,
  textoDe,
} from '../../../../testing/apoio';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { SimuladosService } from '../services/simulados.service';
import { SimuladoDetalheComponent } from './simulado-detalhe/simulado-detalhe.component';
import { SimuladoEditarComponent } from './simulado-editar/simulado-editar.component';
import { SimuladoNovoComponent } from './simulado-novo/simulado-novo.component';
import { SimuladosComponent } from './simulados/simulados.component';

describe('avaliacoes pages', () => {
  const id = IDS_PILOTO.simulado7;

  beforeEach(() => {
    configurarComMock();
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  /* Sem `whenStable`: toast e polling usam timers que ele esperaria. O mock responde na hora. */
  const redesenhar = (fixture: ComponentFixture<unknown>) => {
    fixture.detectChanges();
    TestBed.tick();
    fixture.detectChanges();
  };

  const detalhe = async (aba: string) => {
    const fixture = await renderizar(SimuladoDetalheComponent, { id, aba });
    await atualizar(fixture);
    return fixture;
  };

  it('lists the exams with period, status and reading progress', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(SimuladosComponent);
    const texto = textoDe(fixture);
    expect(texto).toContain('Diagnóstica 1º bim.');
    expect(texto).toContain('09/03/2027 a 13/03/2027');
    expect(texto).toContain('Em aplicação');
    expect(texto).toContain('0 de 2');
    expect(texto).toContain('Novo simulado');
  });

  it('hides writing actions from a reader', async () => {
    await entrar(LEITOR);
    const fixture = await renderizar(SimuladosComponent);
    expect(textoDe(fixture)).not.toContain('Novo simulado');
    expect(textoDe(fixture)).not.toContain('Documentos');
  });

  it('creates an exam through the steps', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(SimuladoNovoComponent);
    const pagina = fixture.componentInstance;

    botao(fixture.nativeElement, 'Avançar').click();
    expect(pagina.passo()).toBe(0);
    pagina.simulado.controls.anoLetivo.setValue(2027);
    pagina.simulado.patchValue({
      nome: 'Simulado SAEB',
      periodoInicio: '2027-05-01',
      periodoFim: '2027-05-02',
    });
    pagina.avancar();
    pagina.simulado.controls.turmaIds.setValue([IDS_PILOTO.turmaB]);
    pagina.avancar();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Template de cartão');
    pagina.prova.escolherTemplate({
      id: IDS_PILOTO.template44,
      qtdQuestoes: 44,
      qtdAlternativas: 4,
    });
    pagina.avancar();
    await atualizar(fixture);
    expect(fixture.nativeElement.querySelectorAll('app-gabarito-tabela tbody tr')).toHaveLength(44);

    elemento<HTMLTextAreaElement>(fixture, '#gabarito-texto').value = '1-A 2-F';
    elemento(fixture, '#gabarito-texto').dispatchEvent(new Event('input'));
    await atualizar(fixture);
    botao(fixture.nativeElement, 'Aplicar à tabela').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('"F" é inválida');
    pagina.prova.preencherDisciplina(1, 44, 'Matemática');
    pagina.avancar();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('1 de 44 respostas');

    pagina.criar();
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith([
      '/avaliacoes/simulados',
      expect.any(String),
      'gabarito',
    ]);
  });

  it('shows the answer key and edits a question with a reason', async () => {
    await entrar(GESTOR);
    const fixture = await detalhe('gabarito');
    expect(textoDe(fixture)).toContain('Objetiva 44');
    expect(fixture.nativeElement.querySelectorAll('app-aba-gabarito tbody tr')).toHaveLength(44);

    botao(fixture.nativeElement, 'Editar').click();
    await atualizar(fixture);
    const resposta = elemento<HTMLSelectElement>(fixture, '#campo-gabarito');
    resposta.value = resposta.options[1].value;
    resposta.dispatchEvent(new Event('change'));
    const motivo = elemento<HTMLTextAreaElement>(fixture, '#campo-motivo');
    motivo.value = 'Gabarito digitado errado.';
    motivo.dispatchEvent(new Event('input'));
    botao(fixture.nativeElement, 'Aplicar alteração').click();
    redesenhar(fixture);
    expect(textoDe(fixture)).toContain('Gabarito digitado errado.');
    expect(fixture.nativeElement.querySelector('app-questao-edicao')).toBeNull();
  });

  it('edits the whole exam while it is a draft', async () => {
    await entrar(GESTOR);
    const fixture = await detalhe('situacao');
    botao(fixture.nativeElement, 'Voltar para rascunho').click();
    TestBed.inject(DialogoService).atual()!.responder(true);
    await Promise.resolve();
    redesenhar(fixture);
    expect(textoDe(fixture)).toContain('Iniciar aplicação');

    fixture.componentRef.setInput('aba', 'gabarito');
    redesenhar(fixture);
    redesenhar(fixture);
    expect(fixture.nativeElement.querySelectorAll('app-gabarito-tabela tbody tr')).toHaveLength(44);
    botao(fixture.nativeElement, 'Salvar gabarito').click();
    redesenhar(fixture);
  });

  it('offers generation and follows the job on the documents tab', async () => {
    await entrar(GESTOR);
    const fixture = await detalhe('documentos');
    expect(textoDe(fixture)).toContain('Nenhum documento gerado.');
    botao(fixture.nativeElement, 'Gerar cartões').click();
    redesenhar(fixture);
    expect(textoDe(fixture)).toContain('Geração de cartões');
    expect(botao(fixture.nativeElement, 'Gerar cartões').disabled).toBe(true);
    fixture.destroy();
  });

  it('keeps the answer key away from a reader', async () => {
    await entrar(LEITOR);
    const fixture = await detalhe('gabarito');
    expect(textoDe(fixture)).toContain('a partir do perfil Operador');
  });

  it('locks classes when editing a started exam', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(SimuladoEditarComponent, { id });
    await atualizar(fixture);
    expect(elemento<HTMLInputElement>(fixture, '#campo-nome').value).toBe('Diagnóstica 1º bim.');
    expect(elemento<HTMLInputElement>(fixture, '#campo-anoLetivo').disabled).toBe(true);
    botao(fixture.nativeElement, 'Salvar').click();
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith([
      '/avaliacoes/simulados',
      id,
      'situacao',
    ]);
  });

  it('shows an excluded exam as read only', async () => {
    await entrar(GESTOR);
    const simulados = TestBed.inject(SimuladosService);
    const criado = await firstValueFrom(
      simulados.criar({
        nome: 'Descartado',
        anoLetivo: 2027,
        periodoInicio: '2027-04-01',
        periodoFim: '2027-04-02',
        turmaIds: [IDS_PILOTO.turmaB],
      }),
    );
    await firstValueFrom(simulados.desativar(criado.id));

    const fixture = await renderizar(SimuladoDetalheComponent, {
      id: criado.id,
      aba: 'situacao',
    });
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Este simulado foi excluído');
    expect(textoDe(fixture)).not.toContain('Iniciar aplicação');

    const edicao = await renderizar(SimuladoEditarComponent, { id: criado.id });
    await atualizar(edicao);
    expect(textoDe(edicao)).toContain('nada pode ser alterado');
    expect(textoDe(edicao)).not.toContain('Salvar');
  });
});
