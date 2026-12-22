import { HttpClient, HttpEventType, provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ProgressoEnvio, enviarComProgresso } from './envio-arquivo';

describe('enviarComProgresso', () => {
  it('reports upload progress and then the response', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withXhr()), provideHttpClientTesting()],
    });
    const emitidos: ProgressoEnvio<{ id: string }>[] = [];
    enviarComProgresso<{ id: string }>(
      TestBed.inject(HttpClient),
      'POST',
      '/x',
      new FormData(),
    ).subscribe((p) => emitidos.push(p));
    const pedido = TestBed.inject(HttpTestingController).expectOne('/x');
    expect(pedido.request.reportUploadProgress).toBe(true);
    pedido.event({ type: HttpEventType.UploadProgress, loaded: 25, total: 100 });
    pedido.event({ type: HttpEventType.UploadProgress, loaded: 100, total: 100 });
    pedido.flush({ id: '1' });

    expect(emitidos).toEqual([
      { progresso: 25, resposta: null },
      { progresso: 99, resposta: null },
      { progresso: 100, resposta: { id: '1' } },
    ]);
  });
});
