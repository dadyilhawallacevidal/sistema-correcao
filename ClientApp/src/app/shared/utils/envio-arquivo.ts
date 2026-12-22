import { HttpClient, HttpContext, HttpEventType } from '@angular/common/http';
import { Observable, filter, map } from 'rxjs';

export interface ProgressoEnvio<T> {
  /** 0 a 100. */
  progresso: number;
  /** Só na última emissão. */
  resposta: T | null;
}

/** Upload `multipart` com progresso (exige o backend XHR, ligado em `app.config.ts`). */
export function enviarComProgresso<T>(
  http: HttpClient,
  metodo: 'POST' | 'PUT',
  url: string,
  corpo: FormData,
  context?: HttpContext,
): Observable<ProgressoEnvio<T>> {
  return http
    .request<T>(metodo, url, {
      body: corpo,
      context,
      observe: 'events',
      reportUploadProgress: true,
    })
    .pipe(
      filter((e) => e.type === HttpEventType.UploadProgress || e.type === HttpEventType.Response),
      map((e) => {
        if (e.type === HttpEventType.Response) return { progresso: 100, resposta: e.body };
        const progresso =
          e.type === HttpEventType.UploadProgress && e.total ? (e.loaded / e.total) * 100 : 0;
        return { progresso: Math.min(99, Math.round(progresso)), resposta: null };
      }),
    );
}
