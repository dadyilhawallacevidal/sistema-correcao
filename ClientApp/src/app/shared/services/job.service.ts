import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { EMPTY, Observable, defer, expand, retry, switchMap, throwError, timer } from 'rxjs';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { environment } from '@env/environment';
import { Job, JobReprocessado, jobTerminado } from '@shared/models/job.model';
import { Pagina, ParametrosListagem } from '@shared/models/pagina.model';
import { lerProblema } from '@shared/models/problema.model';
import { parametrosHttp } from './recurso.service';

/* Contrato do piloto, seção 0: 2 s; sobe para 5 s após 1 min. */
export const INTERVALO_INICIAL = 2000;
export const INTERVALO_LONGO = 5000;
export const DURACAO_INTERVALO_INICIAL = 60_000;

@Injectable({ providedIn: 'root' })
export class JobService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/jobs`;

  listar(parametros: ParametrosListagem = {}): Observable<Pagina<Job>> {
    return this.http.get<Pagina<Job>>(this.url, { params: parametrosHttp(parametros) });
  }

  obter(id: string, context?: HttpContext): Observable<Job> {
    return this.http.get<Job>(`${this.url}/${id}`, { context });
  }

  reprocessar(id: string): Observable<JobReprocessado> {
    return this.http.post<JobReprocessado>(`${this.url}/${id}/reprocessar`, null);
  }

  /**
   * Emite o job a cada consulta e completa em `Concluido` ou `Falhou`. Cancelar a
   * assinatura para o polling. Falha de rede ou 5xx é repetida até 3 vezes; o
   * erro não vira toast: quem assina mostra.
   */
  acompanhar(id: string): Observable<Job> {
    return defer(() => {
      const inicio = Date.now();
      const contexto = new HttpContext().set(SEM_TOAST, true);
      const consultar = () =>
        this.obter(id, contexto).pipe(
          retry({
            count: 3,
            delay: (erro) => {
              const { status } = lerProblema(erro);
              return status === 0 || status >= 500
                ? timer(INTERVALO_LONGO)
                : throwError(() => erro);
            },
          }),
        );
      const espera = () =>
        Date.now() - inicio < DURACAO_INTERVALO_INICIAL ? INTERVALO_INICIAL : INTERVALO_LONGO;
      return consultar().pipe(
        expand((job) => (jobTerminado(job) ? EMPTY : timer(espera()).pipe(switchMap(consultar)))),
      );
    });
  }
}
