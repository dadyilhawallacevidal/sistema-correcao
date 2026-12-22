/* Contrato do piloto, itens 50 a 67. */
import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map, of, switchMap } from 'rxjs';
import { environment } from '@env/environment';
import { Pagina, ParametrosListagem, TAMANHO_MAXIMO } from '@shared/models/pagina.model';
import { DownloadService } from '@shared/services/download.service';
import { parametrosHttp } from '@shared/services/recurso.service';
import { ProgressoEnvio, enviarComProgresso } from '@shared/utils/envio-arquivo';
import { CartaoRevisao } from '../leitura.geometria';
import {
  Alerta,
  Cartao,
  CartaoAceito,
  CartaoDescartado,
  CartaoReprocessado,
  DecisaoRequest,
  DecisaoResposta,
  DescartarRequest,
  FiltroAlertas,
  FiltroCartoes,
  FiltroLotes,
  FlagsRequest,
  FlagsResposta,
  IdentificarRequest,
  Lote,
  LoteDetalhe,
  LoteEnviado,
  LoteReprocessado,
  ProximoRevisao,
  ReprocessarLoteRequest,
  ResumoAlertas,
  TipoImagemCartao,
  TornarValidoResposta,
} from '../models/leitura.model';

const consulta = (filtro: object) => ({ params: parametrosHttp(filtro as ParametrosListagem) });

@Injectable({ providedIn: 'root' })
export class LotesService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/lotes`;

  listar(filtro: FiltroLotes = {}): Observable<Pagina<Lote>> {
    return this.http.get<Pagina<Lote>>(this.url, consulta(filtro));
  }

  obter(id: string): Observable<LoteDetalhe> {
    return this.http.get<LoteDetalhe>(`${this.url}/${id}`);
  }

  enviar(corpo: FormData, context?: HttpContext): Observable<ProgressoEnvio<LoteEnviado>> {
    return enviarComProgresso<LoteEnviado>(this.http, 'POST', this.url, corpo, context);
  }

  reprocessar(
    id: string,
    pedido: ReprocessarLoteRequest,
    context?: HttpContext,
  ): Observable<LoteReprocessado> {
    return this.http.post<LoteReprocessado>(`${this.url}/${id}/reprocessar`, pedido, { context });
  }
}

export interface FiltroFila {
  simuladoId?: string;
  turmaId?: string;
  loteId?: string;
}

@Injectable({ providedIn: 'root' })
export class CartoesService {
  private readonly http = inject(HttpClient);
  private readonly downloads = inject(DownloadService);
  private readonly url = `${environment.apiUrl}/cartoes`;

  listar(filtro: FiltroCartoes = {}): Observable<Pagina<Cartao>> {
    return this.http.get<Pagina<Cartao>>(this.url, consulta(filtro));
  }

  obter(id: string): Observable<CartaoRevisao> {
    return this.http.get<CartaoRevisao>(`${this.url}/${id}`);
  }

  imagem(id: string, tipo: TipoImagemCartao): Observable<Blob> {
    return this.downloads.obter(`${this.url}/${id}/imagem`, { tipo });
  }

  recorte(id: string, numero: number): Observable<Blob> {
    return this.downloads.obter(`${this.url}/${id}/questoes/${numero}/recorte`);
  }

  /**
   * Próximo cartão em revisão depois de `depoisDe`, voltando ao início da fila se
   * preciso; `null` quando não há outro além de `atualId`.
   */
  proximo(filtro: FiltroFila, depoisDe?: number, atualId?: string): Observable<ProximoRevisao | null> {
    const outro = (p: ProximoRevisao | null) => (p && p.cartaoId !== atualId ? p : null);
    return this.buscarProximo(filtro, depoisDe).pipe(
      switchMap((p) =>
        outro(p) || depoisDe === undefined
          ? of(outro(p))
          : this.buscarProximo(filtro).pipe(map(outro)),
      ),
    );
  }

  private buscarProximo(filtro: FiltroFila, depoisDe?: number): Observable<ProximoRevisao | null> {
    const { turmaId, ...demais } = filtro;
    if (!turmaId) {
      return this.http.get<ProximoRevisao | null>(
        `${environment.apiUrl}/revisao/proximo`,
        consulta({ ...demais, depoisDe }),
      );
    }
    // `/revisao/proximo` não filtra por turma: escolhe na listagem (até 100 cartões).
    return this.listar({ ...filtro, estado: 'RequerRevisao', tamanho: TAMANHO_MAXIMO }).pipe(
      map(({ itens, total }) => {
        const achado = itens
          .filter((c) => c.numero > (depoisDe ?? 0))
          .sort((a, b) => a.numero - b.numero)[0];
        return achado ? { cartaoId: achado.id, numero: achado.numero, restantes: total } : null;
      }),
    );
  }

  decidir(id: string, numero: number, pedido: DecisaoRequest): Observable<DecisaoResposta> {
    return this.http.put<DecisaoResposta>(`${this.url}/${id}/questoes/${numero}/decisao`, pedido);
  }

  marcarFlags(id: string, pedido: FlagsRequest): Observable<FlagsResposta> {
    return this.http.put<FlagsResposta>(`${this.url}/${id}/flags`, pedido);
  }

  confirmar(id: string, versao: number): Observable<CartaoAceito> {
    return this.http.post<CartaoAceito>(`${this.url}/${id}/confirmar`, { versao });
  }

  identificar(id: string, pedido: IdentificarRequest): Observable<CartaoAceito> {
    return this.http.post<CartaoAceito>(`${this.url}/${id}/identificar`, pedido);
  }

  descartar(id: string, pedido: DescartarRequest): Observable<CartaoDescartado> {
    return this.http.post<CartaoDescartado>(`${this.url}/${id}/descartar`, pedido);
  }

  tornarValido(id: string, versao: number): Observable<TornarValidoResposta> {
    return this.http.post<TornarValidoResposta>(`${this.url}/${id}/tornar-valido`, { versao });
  }

  reprocessar(id: string, motivo: string): Observable<CartaoReprocessado> {
    return this.http.post<CartaoReprocessado>(`${this.url}/${id}/reprocessar`, { motivo });
  }
}

@Injectable({ providedIn: 'root' })
export class AlertasService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/alertas`;

  listar(filtro: FiltroAlertas = {}): Observable<Pagina<Alerta>> {
    return this.http.get<Pagina<Alerta>>(this.url, consulta(filtro));
  }

  resumo(filtro: Pick<FiltroAlertas, 'simuladoId' | 'loteId' | 'unidadeId'> = {}) {
    return this.http.get<ResumoAlertas>(`${this.url}/resumo`, consulta(filtro));
  }
}
