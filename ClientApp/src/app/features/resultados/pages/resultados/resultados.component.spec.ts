import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { DialogoService } from '@shared/services/dialogo.service';
import {
  GESTOR,
  LEITOR,
  atualizar,
  botao,
  configurarComMock,
  entrar,
  renderizar,
  textoDe,
} from '../../../../../testing/apoio';
import { IDS_PILOTO } from '../../../../mock/piloto/base';
import { ResultadosService } from '../../services/resultados.service';
import { ResultadosComponent } from './resultados.component';

describe('ResultadosComponent', () => {
  beforeEach(() => configurarComMock());

  it('shows the summary, charts and classes, and drills down into a class', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(ResultadosComponent, { simuladoId: IDS_PILOTO.simulado7 });
    await atualizar(fixture);

    const texto = textoDe(fixture);
    expect(texto).toContain('Diagnóstica 1º bim.');
    expect(texto).toContain('7,50');
    expect(texto).toContain('Distribuição de notas');
    expect(texto).toContain('Acerto por questão');
    expect(texto).toContain('5º ano B');

    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    botao(fixture.nativeElement, 'Ver alunos').click();
    expect(navegar).toHaveBeenCalledWith(['/resultados'], {
      queryParams: expect.objectContaining({ visao: 'alunos', turmaId: expect.any(String) }),
    });

    fixture.componentRef.setInput('visao', 'alunos');
    fixture.componentRef.setInput('turmaId', IDS_PILOTO.turmaB);
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Alunos da turma 5º ano B');
    expect(textoDe(fixture)).toContain('Bruno Exemplo');
    expect(textoDe(fixture)).not.toContain('Carla Exemplo');
  });

  it('recalculates after confirmation and follows the job', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(ResultadosComponent, { simuladoId: IDS_PILOTO.simulado7 });
    await atualizar(fixture);
    vi.spyOn(TestBed.inject(DialogoService), 'confirmar').mockResolvedValue(true);

    botao(fixture.nativeElement, 'Recalcular').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Recálculo dos resultados');
  });

  it('asks for a simulation and hides recalculation from a reader', async () => {
    await entrar(LEITOR);
    const fixture = await renderizar(ResultadosComponent);
    expect(textoDe(fixture)).toContain('Escolha um simulado');

    fixture.componentRef.setInput('simuladoId', IDS_PILOTO.simulado7);
    await atualizar(fixture);
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Exportar CSV');
    expect(textoDe(fixture)).not.toContain('Recalcular');
  });

  it('exports the selection as CSV or XLSX', async () => {
    await entrar(GESTOR);
    const exportar = vi
      .spyOn(TestBed.inject(ResultadosService), 'exportar')
      .mockReturnValue(of(''));
    const fixture = await renderizar(ResultadosComponent, { simuladoId: IDS_PILOTO.simulado7 });
    await atualizar(fixture);

    botao(fixture.nativeElement, 'Exportar XLSX').click();
    botao(fixture.nativeElement, 'Exportar CSV').click();
    expect(exportar.mock.calls.map((c) => c[2])).toEqual(['xlsx', 'csv']);
  });

  it('shows the answer key and the counts per question', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(ResultadosComponent, { simuladoId: IDS_PILOTO.simulado7 });
    await atualizar(fixture);

    const texto = textoDe(fixture);
    expect(texto).toContain('Gabarito');
    expect(
      fixture.nativeElement.querySelector('app-grafico-questoes li').getAttribute('aria-label'),
    ).toBe('Questão 1 · Língua Portuguesa · gabarito A · 100% (2 de 2)');
  });
});
