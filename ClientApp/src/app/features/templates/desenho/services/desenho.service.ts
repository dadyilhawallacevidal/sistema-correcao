import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { DownloadService } from '@shared/services/download.service';
import {
  DesenhoResponse,
  ImportarDesenhoRequest,
  RenderizarDesenhoRequest,
  SalvarDesenhoRequest,
} from '../../models/desenho.model';
import { ExtrairLayoutAceito } from '../../models/templates.model';

/** Os cinco endpoints de `contracts/api-desenho.md`. */
@Injectable({ providedIn: 'root' })
export class DesenhoService {
  private readonly http = inject(HttpClient);
  private readonly downloads = inject(DownloadService);

  private url(templateId: string): string {
    return `${environment.apiUrl}/templates/${templateId}/desenho`;
  }

  obter(templateId: string): Observable<DesenhoResponse> {
    return this.http.get<DesenhoResponse>(this.url(templateId));
  }

  salvar(
    templateId: string,
    pedido: SalvarDesenhoRequest,
    context?: HttpContext,
  ): Observable<DesenhoResponse> {
    return this.http.put<DesenhoResponse>(this.url(templateId), pedido, { context });
  }

  /** PNG de 1240 px do rascunho salvo, como o servidor o desenharia. */
  previa(templateId: string): Observable<Blob> {
    return this.downloads.obter(`${this.url(templateId)}/previa`);
  }

  /** 202: a versão nasce `Extraindo` e o job a conclui. */
  renderizar(
    templateId: string,
    pedido: RenderizarDesenhoRequest,
    context?: HttpContext,
  ): Observable<ExtrairLayoutAceito> {
    return this.http.post<ExtrairLayoutAceito>(`${this.url(templateId)}/renderizar`, pedido, {
      context,
    });
  }

  importarDe(
    templateId: string,
    origemTemplateId: string,
    pedido: ImportarDesenhoRequest,
    context?: HttpContext,
  ): Observable<DesenhoResponse> {
    return this.http.post<DesenhoResponse>(
      `${this.url(templateId)}/importar-de/${origemTemplateId}`,
      pedido,
      { context },
    );
  }
}
