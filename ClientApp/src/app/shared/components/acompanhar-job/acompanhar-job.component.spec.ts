import { TestBed } from '@angular/core/testing';
import { IDS } from '../../../mock/mock-dados';
import { mockApi } from '../../../mock/mock.interceptor';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { MARINA, botao, configurarComMock, entrar, textoDe } from '../../../../testing/apoio';
import { AcompanharJobComponent } from './acompanhar-job.component';

describe('AcompanharJobComponent against the mock jobs', () => {
  beforeEach(async () => {
    configurarComMock();
    await entrar(MARINA, IDS.manaus);
    vi.useFakeTimers();
  });
  afterEach(() => vi.useRealTimers());

  const criar = (jobId: string | null, permiteReprocessar = false) => {
    const fixture = TestBed.createComponent(AcompanharJobComponent);
    fixture.componentRef.setInput('jobId', jobId);
    fixture.componentRef.setInput('permiteReprocessar', permiteReprocessar);
    fixture.detectChanges();
    return fixture;
  };
  const passar = (fixture: ReturnType<typeof criar>, ms = 2000) => {
    vi.advanceTimersByTime(ms);
    fixture.detectChanges();
  };

  it('shows the failure, reprocesses and follows the job to the end', () => {
    const fixture = criar(IDS_PILOTO.jobFalho, true);
    const fim: string[] = [];
    fixture.componentInstance.falhou.subscribe((j) => fim.push(j.estado));
    fixture.componentInstance.concluido.subscribe((j) => fim.push(j.estado));
    expect(textoDe(fixture)).toContain('Falha ao ler o master.');

    botao(fixture.nativeElement, 'Reprocessar').click();
    fixture.detectChanges();
    expect(textoDe(fixture)).toContain('Processando');
    passar(fixture);
    passar(fixture);

    expect(textoDe(fixture)).toContain('Concluído');
    expect(textoDe(fixture)).toContain('56 de 56');
    expect(fim).toEqual(['Concluido']);
  });

  it('stops asking once destroyed', () => {
    const chamadas = vi.spyOn(mockApi, 'responder');
    const fixture = criar(IDS_PILOTO.jobFalho, true);
    botao(fixture.nativeElement, 'Reprocessar').click();
    fixture.detectChanges();
    const antes = chamadas.mock.calls.length;
    fixture.destroy();
    vi.advanceTimersByTime(30_000);
    expect(chamadas.mock.calls.length).toBe(antes);
  });

  it('shows the error of an unknown job with a retry button, and nothing without a job', () => {
    expect(textoDe(criar(null)).trim()).toBe('');
    const fixture = criar('inexistente');
    expect(textoDe(fixture)).toContain('Recurso não encontrado.');
    expect(botao(fixture.nativeElement, 'Tentar novamente')).toBeTruthy();
  });
});
