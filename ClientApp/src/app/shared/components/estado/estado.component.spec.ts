import { TestBed } from '@angular/core/testing';
import { opcoesEstado } from '@shared/utils/estados';
import { elemento, renderizar } from '../../../../testing/apoio';
import { BarraProgressoComponent } from '../barra-progresso';
import { PassosComponent } from '../passos';
import { EstadoComponent } from './estado.component';

describe('status widgets', () => {
  beforeEach(() => TestBed.configureTestingModule({}));

  it('labels and colors a contract state', async () => {
    const fixture = await renderizar(EstadoComponent, {
      maquina: 'lote',
      estado: 'ConcluidoComPendencias',
    });
    const pill = elemento(fixture, 'span');
    expect(pill.textContent).toBe('Com pendências');
    expect(pill.classList).toContain('pill-warning');
  });

  it('offers every state of a machine as filter options', () => {
    expect(opcoesEstado('simulado').map((o) => o.valor)).toEqual([
      '',
      'Rascunho',
      'EmAplicacao',
      'Encerrado',
    ]);
  });

  it('clamps the progress and leaves it out when unknown', async () => {
    const barra = await renderizar(BarraProgressoComponent, { valor: 140 });
    expect(elemento(barra, '[role=progressbar]').getAttribute('aria-valuenow')).toBe('100');
    barra.componentRef.setInput('valor', null);
    barra.detectChanges();
    expect(elemento(barra, '[role=progressbar]').hasAttribute('aria-valuenow')).toBe(false);
  });

  it('marks the current step', async () => {
    const fixture = await renderizar(PassosComponent, { passos: ['Arquivo', 'Mapear'], atual: 1 });
    expect(elemento(fixture, '[aria-current=step]').textContent).toContain('Mapear');
  });
});
