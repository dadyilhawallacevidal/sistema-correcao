import { HttpErrorResponse, HttpHeaders, HttpInterceptorFn, HttpRequest, HttpResponse } from '@angular/common/http';
import { Observable, delay, dematerialize, from, materialize, of, switchMap, throwError } from 'rxjs';
import { ArquivoMock, MockApi } from './mock-api';
import { MockErro } from './mock-erro';
import { ArquivoResposta, CorpoMultipart } from './piloto/apoio-mock';

export const configMock = { atraso: 150 };
export const mockApi = new MockApi(typeof localStorage === 'undefined' ? null : localStorage);

/** Atende tudo sob `/api/v1` sem rede. Precisa ser o último interceptor. */
export const mockInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/v1')) return next(req);
  const resposta =
    req.body instanceof FormData
      ? from(lerMultipart(req.body)).pipe(switchMap((corpo) => atender(req, corpo)))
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
    const body =
      r.body instanceof ArquivoResposta ? new Blob([r.body.conteudo], { type: r.body.tipo }) : r.body;
    return of(
      new HttpResponse({ status: r.status, body, headers: new HttpHeaders(r.headers ?? {}), url: req.url }),
    );
  } catch (erro) {
    if (!(erro instanceof MockErro)) return throwError(() => erro);
    const problema = {
      type: `urn:sc:problema:${erro.codigo}`,
      title: erro.title,
      status: erro.status,
      codigo: erro.codigo,
      errors: erro.errors,
    };
    return throwError(
      () =>
        new HttpErrorResponse({
          status: erro.status,
          url: req.url,
          headers: new HttpHeaders(erro.headers),
          // Como o HttpClient real: em download, o erro também chega como Blob.
          error:
            req.responseType === 'blob'
              ? new Blob([JSON.stringify(problema)], { type: 'application/problem+json' })
              : problema,
        }),
    );
  }
}

async function lerMultipart(formulario: FormData): Promise<CorpoMultipart> {
  const corpo: CorpoMultipart = { arquivos: [], campos: {} };
  for (const [nome, valor] of formulario.entries()) {
    if (typeof valor === 'string') {
      corpo.campos[nome] = valor;
      continue;
    }
    const arquivo = { nome: valor.name, tipo: valor.type, tamanho: valor.size, dataUrl: '' };
    if (nome === 'arquivo') corpo.arquivo = { ...arquivo, dataUrl: await comoDataUrl(valor) };
    else corpo.arquivos.push(arquivo);
  }
  return corpo;
}

function comoDataUrl(arquivo: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const leitor = new FileReader();
    leitor.onload = () => resolve(leitor.result as string);
    leitor.onerror = () => reject(leitor.error);
    leitor.readAsDataURL(arquivo);
  });
}
