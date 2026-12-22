import { HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DownloadService } from '@shared/services/download.service';
import { RecursoService } from '@shared/services/recurso.service';
import { ProgressoEnvio, enviarComProgresso } from '@shared/utils/envio-arquivo';
import {
  Calibracao,
  CalibracaoValores,
  CargaInicialRequest,
  CargaInicialResposta,
  ExtrairLayoutAceito,
  ExtrairLayoutRequest,
  LayoutDetalhe,
  LayoutResumo,
  MasterEnviado,
  SituacaoLayout,
  SituacaoTemplate,
  Template,
  TemplateDetalhe,
  TemplatePayload,
} from '../models/templates.model';

/** Contrato do piloto, itens 18 a 35 (as posições, item 32, ainda não têm tela). */
@Injectable({ providedIn: 'root' })
export class TemplatesService extends RecursoService<Template, TemplatePayload> {
  private readonly downloads = inject(DownloadService);

  constructor() {
    super('templates');
  }

  /** `GET /templates/{id}` tem representação própria, diferente da linha da lista. */
  detalhar(id: string): Observable<TemplateDetalhe> {
    return this.http.get<TemplateDetalhe>(`${this.url}/${id}`);
  }

  enviarMaster(id: string, arquivo: File): Observable<ProgressoEnvio<MasterEnviado>> {
    const corpo = new FormData();
    corpo.append('arquivo', arquivo);
    return enviarComProgresso<MasterEnviado>(this.http, 'PUT', `${this.url}/${id}/master`, corpo);
  }

  master(id: string): Observable<Blob> {
    return this.downloads.obter(`${this.url}/${id}/master`);
  }

  extrair(
    id: string,
    pedido: ExtrairLayoutRequest,
    context?: HttpContext,
  ): Observable<ExtrairLayoutAceito> {
    return this.http.post<ExtrairLayoutAceito>(`${this.url}/${id}/layouts`, pedido, { context });
  }

  layouts(id: string): Observable<LayoutResumo[]> {
    return this.http.get<LayoutResumo[]>(`${this.url}/${id}/layouts`);
  }

  layout(id: string, versao: number): Observable<LayoutDetalhe> {
    return this.http.get<LayoutDetalhe>(`${this.url}/${id}/layouts/${versao}`);
  }

  previa(id: string, versao: number): Observable<Blob> {
    return this.downloads.obter(`${this.url}/${id}/layouts/${versao}/previa`);
  }

  publicarLayout(id: string, versao: number): Observable<{ situacao: SituacaoLayout }> {
    return this.http.post<{ situacao: SituacaoLayout }>(
      `${this.url}/${id}/layouts/${versao}/publicar`,
      null,
    );
  }

  arquivarLayout(id: string, versao: number): Observable<{ situacao: SituacaoLayout }> {
    return this.http.post<{ situacao: SituacaoLayout }>(
      `${this.url}/${id}/layouts/${versao}/arquivar`,
      null,
    );
  }

  calibracao(id: string): Observable<Calibracao> {
    return this.http.get<Calibracao>(`${this.url}/${id}/calibracao`);
  }

  salvarCalibracao(
    id: string,
    valores: CalibracaoValores,
    context?: HttpContext,
  ): Observable<Calibracao> {
    return this.http.put<Calibracao>(`${this.url}/${id}/calibracao`, valores, { context });
  }

  ativar(id: string): Observable<{ situacao: SituacaoTemplate }> {
    return this.http.post<{ situacao: SituacaoTemplate }>(`${this.url}/${id}/ativar`, null);
  }

  arquivar(id: string): Observable<{ situacao: SituacaoTemplate }> {
    return this.http.post<{ situacao: SituacaoTemplate }>(`${this.url}/${id}/arquivar`, null);
  }

  cargaInicial(
    pedido: CargaInicialRequest,
    context?: HttpContext,
  ): Observable<CargaInicialResposta> {
    return this.http.post<CargaInicialResposta>(`${this.url}/carga-inicial`, pedido, { context });
  }
}
