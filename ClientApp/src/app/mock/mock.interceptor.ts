import { HttpErrorResponse, HttpHeaders, HttpInterceptorFn, HttpRequest, HttpResponse } from '@angular/common/http';
import { Observable, delay, dematerialize, from, materialize, of, switchMap, throwError } from 'rxjs';
import { ArquivoMock, MockApi } from './mock-api';
import { MockErro } from './mock-erro';

export const configMock = { atraso: 150 };
export const mockApi = new MockApi(typeof localStorage === 'undefined' ? null : localStorage);

/** Atende tudo sob `/api/v1` sem rede. Precisa ser o último interceptor. */
export const mockInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/v1')) return next(req);
  const resposta =
    req.body instanceof FormData
      ? from(lerArquivo(req.body)).pipe(switchMap((arquivo) => atender(req, { arquivo })))
      : atender(req, req.body);
  return configMock.atraso
    ? resposta.pipe(materialize(), delay(configMock.atraso), dematerialize())
    : resposta;
};

function atender(req: HttpRequest<unknown>, corpo: unknown): Observable<HttpResponse<unknown>> {
  const url = new URL(req.urlWithParams, 'http://mock');
  const token = req.headers.get('Authorization')?.replace('Bearer ', '') ?? null;
  try {
    const r = mockApi.responder(req.method, url.pathname.slice('/api/v1'.length), url.searchParams, corpo, token);
    return of(new HttpResponse({ status: r.status, body: r.body, url: req.url }));
  } catch (erro) {
    if (!(erro instanceof MockErro)) return throwError(() => erro);
    return throwError(
      () =>
        new HttpErrorResponse({
          status: erro.status,
          url: req.url,
          headers: new HttpHeaders(erro.headers),
          error: {
            type: `urn:sc:problema:${erro.codigo}`,
            title: erro.title,
            status: erro.status,
            codigo: erro.codigo,
            errors: erro.errors,
          },
        }),
    );
  }
}

function lerArquivo(corpo: FormData): Promise<ArquivoMock> {
  const arquivo = corpo.get('arquivo') as File;
  return new Promise((resolve, reject) => {
    const leitor = new FileReader();
    leitor.onload = () =>
      resolve({ dataUrl: leitor.result as string, tipo: arquivo.type, tamanho: arquivo.size });
    leitor.onerror = () => reject(leitor.error);
    leitor.readAsDataURL(arquivo);
  });
}
