import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Job } from '@shared/models/job.model';
import { JobService } from './job.service';

const job = (estado: Job['estado'], processados = 0) =>
  ({
    id: 'j',
    tipo: 'ProcessarLote',
    estado,
    total: 10,
    processados,
    falhas: 0,
    erro: null,
  }) as Job;

describe('JobService polling', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  const consultar = (resposta: Job) => http.expectOne('/api/v1/jobs/j').flush(resposta);

  it('polls every 2 s, every 5 s after a minute, and completes on a final state', () => {
    const estados: string[] = [];
    let completou = false;
    TestBed.inject(JobService)
      .acompanhar('j')
      .subscribe({ next: (j) => estados.push(j.estado), complete: () => (completou = true) });

    consultar(job('NaFila'));
    vi.advanceTimersByTime(1999);
    http.expectNone('/api/v1/jobs/j');
    vi.advanceTimersByTime(1);
    consultar(job('Processando', 5));

    vi.setSystemTime(Date.now() + 60_000);
    vi.advanceTimersByTime(2000);
    consultar(job('Processando', 6));
    vi.advanceTimersByTime(4999);
    http.expectNone('/api/v1/jobs/j');
    vi.advanceTimersByTime(1);
    consultar(job('Concluido', 10));

    expect(estados).toEqual(['NaFila', 'Processando', 'Processando', 'Concluido']);
    expect(completou).toBe(true);
    vi.advanceTimersByTime(60_000);
  });

  it('stops polling when unsubscribed', () => {
    const assinatura = TestBed.inject(JobService).acompanhar('j').subscribe();
    consultar(job('Processando'));
    assinatura.unsubscribe();
    vi.advanceTimersByTime(60_000);
    http.expectNone('/api/v1/jobs/j');
  });

  it('retries a server failure and gives up on a client error', () => {
    let erro = 0;
    TestBed.inject(JobService)
      .acompanhar('j')
      .subscribe({ error: (e) => (erro = e.status) });
    http.expectOne('/api/v1/jobs/j').flush({}, { status: 503, statusText: 'x' });
    vi.advanceTimersByTime(5000);
    http.expectOne('/api/v1/jobs/j').flush({}, { status: 404, statusText: 'x' });
    vi.advanceTimersByTime(60_000);
    expect(erro).toBe(404);
  });
});
