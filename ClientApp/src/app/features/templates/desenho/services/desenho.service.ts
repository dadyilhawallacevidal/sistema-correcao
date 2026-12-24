import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { DownloadService } from '@shared/services/download.service';
import {
  DesenhoResponse,
  ImagemDoDesenho,
  ImportarDeArquivoRequest,
  ImportarDesenhoRequest,
  RenderizarDesenhoRequest,
  SalvarDesenhoRequest,
} from '../../models/desenho.model';
import { ExtrairLayoutAceito } from '../../models/templates.model';

/** Os endpoints de `contracts/api-desenho.md` e `api-desenho-v2.md`. */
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

  importarDeArquivo(
    templateId: string,
    pedido: ImportarDeArquivoRequest,
    context?: HttpContext,
  ): Observable<DesenhoResponse> {
    return this.http.post<DesenhoResponse>(`${this.url(templateId)}/importar-de-arquivo`, pedido, {
      context,
    });
  }

  imagens(templateId: string): Observable<ImagemDoDesenho[]> {
    return this.http.get<ImagemDoDesenho[]>(`${this.url(templateId)}/imagens`);
  }

  enviarImagem(
    templateId: string,
    arquivo: File,
    context?: HttpContext,
  ): Observable<ImagemDoDesenho> {
    const corpo = new FormData();
    corpo.append('arquivo', arquivo);
    return this.http.post<ImagemDoDesenho>(`${this.url(templateId)}/imagens`, corpo, { context });
  }

  /** PNG guardado; vai por `HttpClient` (com o token), não por link direto. */
  imagem(templateId: string, imagemId: string): Observable<Blob> {
    return this.downloads.obter(`${this.url(templateId)}/imagens/${imagemId}`);
  }

  apagarImagem(templateId: string, imagemId: string, context?: HttpContext): Observable<void> {
    return this.http.delete<void>(`${this.url(templateId)}/imagens/${imagemId}`, { context });
  }
}
