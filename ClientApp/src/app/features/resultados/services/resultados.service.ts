import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { Pagina, ParametrosListagem } from '@shared/models/pagina.model';
import { DownloadService } from '@shared/services/download.service';
import { parametrosHttp } from '@shared/services/recurso.service';
import {
  FiltroResultados,
  ResultadoAluno,
  ResultadoDetalhe,
  ResumoTurma,
  ResumoUnidade,
} from '../models/resultados.model';
import { ResumoComQuestoes } from '../resultados.extensoes';

/** Contrato do piloto, seção 3.5 (itens 68 a 74). */
@Injectable({ providedIn: 'root' })
export class ResultadosService {
  private readonly http = inject(HttpClient);
  private readonly downloads = inject(DownloadService);

  listar(simuladoId: string, filtro: FiltroResultados = {}): Observable<Pagina<ResultadoAluno>> {
    return this.pagina(`${this.url(simuladoId)}/resultados`, filtro);
  }

  obter(simuladoId: string, alunoId: string, context?: HttpContext): Observable<ResultadoDetalhe> {
    return this.http.get<ResultadoDetalhe>(`${this.url(simuladoId)}/resultados/${alunoId}`, {
      context,
    });
  }

  resumo(simuladoId: string, context?: HttpContext): Observable<ResumoComQuestoes> {
    return this.http.get<ResumoComQuestoes>(`${this.url(simuladoId)}/resumo`, { context });
  }

  turmas(simuladoId: string, filtro: ParametrosListagem = {}): Observable<Pagina<ResumoTurma>> {
    return this.pagina(`${this.url(simuladoId)}/resumo/turmas`, filtro);
  }

  unidades(simuladoId: string, filtro: ParametrosListagem = {}): Observable<Pagina<ResumoUnidade>> {
    return this.pagina(`${this.url(simuladoId)}/resumo/unidades`, filtro);
  }

  recalcular(simuladoId: string): Observable<{ jobId: string }> {
    return this.http.post<{ jobId: string }>(`${this.url(simuladoId)}/recalcular`, null);
  }

  /** Baixa o CSV (autenticado) e emite o nome do arquivo salvo. */
  exportar(
    simuladoId: string,
    filtro: { unidadeId?: string; turmaId?: string } = {},
  ): Observable<string> {
    return this.downloads.baixar(
      `${this.url(simuladoId)}/resultados.csv`,
      filtro,
      'resultados.csv',
    );
  }

  private url(simuladoId: string): string {
    return `${environment.apiUrl}/simulados/${encodeURIComponent(simuladoId)}`;
  }

  private pagina<T>(url: string, filtro: ParametrosListagem): Observable<Pagina<T>> {
    return this.http.get<Pagina<T>>(url, { params: parametrosHttp(filtro) });
  }
}
