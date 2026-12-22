import { HttpContext } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { JobAceito } from '@shared/models/job.model';
import { Pagina, ParametrosListagem } from '@shared/models/pagina.model';
import { RecursoService, parametrosHttp } from '@shared/services/recurso.service';
import {
  Documento,
  GerarDocumentosRequest,
  HistoricoQuestao,
  Prova,
  ProvaPayload,
  QuestaoPatch,
  QuestaoPatchResposta,
  Simulado,
  SimuladoDetalhe,
  SimuladoPayload,
  SituacaoSimulado,
  TransicaoRequest,
} from '../models/avaliacoes.model';

/** 201 de `POST /simulados` (contrato, item 38). */
export interface SimuladoCriado {
  id: string;
  codigo: number;
  situacao: SituacaoSimulado;
  temProva: boolean;
}

/** Contrato 3.3, itens 36 a 49. */
@Injectable({ providedIn: 'root' })
export class SimuladosService extends RecursoService<Simulado, SimuladoPayload, SimuladoCriado> {
  constructor() {
    super('simulados');
  }

  detalhe(id: string): Observable<SimuladoDetalhe> {
    return this.http.get<SimuladoDetalhe>(`${this.url}/${id}`);
  }

  transicionar(
    id: string,
    pedido: TransicaoRequest,
    context?: HttpContext,
  ): Observable<{ id: string; situacao: SituacaoSimulado }> {
    return this.http.post<{ id: string; situacao: SituacaoSimulado }>(
      `${this.url}/${id}/transicoes`,
      pedido,
      { context },
    );
  }

  prova(id: string, context?: HttpContext): Observable<Prova> {
    return this.http.get<Prova>(`${this.url}/${id}/prova`, { context });
  }

  salvarProva(id: string, payload: ProvaPayload, context?: HttpContext): Observable<Prova> {
    return this.http.put<Prova>(`${this.url}/${id}/prova`, payload, { context });
  }

  editarQuestao(
    id: string,
    numero: number,
    patch: QuestaoPatch,
    context?: HttpContext,
  ): Observable<QuestaoPatchResposta> {
    return this.http.patch<QuestaoPatchResposta>(
      `${this.url}/${id}/prova/questoes/${numero}`,
      patch,
      { context },
    );
  }

  historico(id: string, parametros: ParametrosListagem = {}): Observable<Pagina<HistoricoQuestao>> {
    return this.http.get<Pagina<HistoricoQuestao>>(`${this.url}/${id}/prova/historico`, {
      params: parametrosHttp(parametros),
    });
  }

  documentos(id: string): Observable<Documento[]> {
    return this.http.get<Documento[]>(`${this.url}/${id}/documentos`);
  }

  gerarDocumentos(id: string, pedido: GerarDocumentosRequest): Observable<JobAceito> {
    return this.http.post<JobAceito>(`${this.url}/${id}/documentos`, pedido);
  }

  urlDocumento(documentoId: string): string {
    return `${environment.apiUrl}/documentos/${documentoId}/conteudo`;
  }

  urlZip(id: string): string {
    return `${this.url}/${id}/documentos/zip`;
  }
}
