import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, catchError, of, tap } from 'rxjs';
import { environment } from '@env/environment';
import { lerProblema } from '@shared/models/problema.model';
import { ToastService } from '@shared/services/toast.service';
import { SEM_TOAST } from '../interceptors/contexto';
import { Identidade } from '../models/auth.model';
import { TemaService } from './tema.service';

const CHAVE_DOMINIO = 'sc.dominio';

@Injectable({ providedIn: 'root' })
export class IdentidadeService {
  private readonly http = inject(HttpClient);
  private readonly tema = inject(TemaService);
  private readonly toast = inject(ToastService);

  /** `null` = domínio desconhecido: identidade neutra da plataforma. */
  readonly identidade = signal<Identidade | null>(null);

  dominio(): string {
    if (environment.permitirDominioNaUrl) {
      const daUrl = new URLSearchParams(window.location.search).get('dominio');
      if (daUrl) sessionStorage.setItem(CHAVE_DOMINIO, daUrl);
      const salvo = sessionStorage.getItem(CHAVE_DOMINIO);
      if (salvo) return salvo;
    }
    return environment.dominio ?? window.location.hostname;
  }

  carregar(): Observable<Identidade | null> {
    const context = new HttpContext().set(SEM_TOAST, true);
    const params = { dominio: this.dominio() };
    return this.http
      .get<Identidade>(`${environment.apiUrl}/publico/identidade`, { params, context })
      .pipe(
        catchError((erro) => {
          // 404 é domínio não cadastrado; o resto é falha e precisa aparecer.
          const problema = lerProblema(erro);
          if (problema.status !== 404) this.toast.erro(problema.title);
          return of(null);
        }),
        tap((identidade) => {
          this.identidade.set(identidade);
          this.tema.aplicar(identidade?.tema);
        }),
      );
  }
}
