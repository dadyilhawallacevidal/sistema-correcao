import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, firstValueFrom, from, map, of, shareReplay, switchMap, tap, throwError } from 'rxjs';
import { environment } from '@env/environment';
import { FORMULARIO } from '@shared/forms/envio';
import { lerProblema } from '@shared/models/problema.model';
import { ToastService } from '@shared/services/toast.service';
import { SEM_TOAST } from '../interceptors/contexto';
import { AuthResponse, LoginRequest, MeResponse, TrocarSenhaRequest } from '../models/auth.model';
import { temPerfilMinimo } from '../models/perfil.model';
import { CHAVE_SESSAO, SessaoPersistida, SessaoStorageService } from './sessao-storage.service';
import { TemaService } from './tema.service';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly armazenamento = inject(SessaoStorageService);
  private readonly tema = inject(TemaService);
  private readonly toast = inject(ToastService);
  private readonly url = `${environment.apiUrl}/auth`;

  private accessToken: string | null = null;
  private renovacao: Observable<AuthResponse> | null = null;

  readonly me = signal<MeResponse | null>(null);
  readonly trocaPendente = signal(false);
  readonly autenticado = computed(() => this.me() !== null);
  readonly perfil = computed(() => this.me()?.usuario.perfil);

  /** Token restrito a uma unidade: o servidor recusa escrita em unidades e usuários (403). */
  readonly restritoAUnidade = computed(() => !!this.me()?.unidadeAtiva);

  /** Quem não é admin de empresa/plataforma só opera com um cliente ativo. */
  readonly precisaSelecionarCliente = computed(() => {
    const me = this.me();
    return (
      !!me &&
      !me.clienteAtivo &&
      me.clientesDisponiveis.length > 0 &&
      !temPerfilMinimo(me.usuario.perfil, 'AdminEmpresa')
    );
  });

  constructor() {
    // Outra aba trocou de usuário ou cliente, ou saiu: recarrega para não misturar tenants.
    window.addEventListener('storage', (evento) => {
      const me = this.me();
      if (evento.key !== CHAVE_SESSAO || !me) return;
      const nova = this.armazenamento.ler();
      if (!nova || nova.usuarioId !== me.usuario.id || nova.clienteId !== (me.clienteAtivo?.id ?? null)) {
        window.location.reload();
      }
    });
  }

  token(): string | null {
    return this.accessToken;
  }

  temRefresh(): boolean {
    return this.armazenamento.ler() !== null;
  }

  login(pedido: LoginRequest): Observable<AuthResponse> {
    const context = new HttpContext().set(SEM_TOAST, true);
    return this.http
      .post<AuthResponse>(`${this.url}/login`, pedido, { context })
      .pipe(switchMap((r) => this.iniciar(r, pedido.manterConectado)));
  }

  trocarSenha(pedido: TrocarSenhaRequest): Observable<AuthResponse> {
    const context = new HttpContext().set(FORMULARIO, true);
    return this.http
      .post<AuthResponse>(`${this.url}/trocar-senha`, pedido, { context })
      .pipe(switchMap((r) => this.iniciar(r)));
  }

  trocarCliente(clienteId: string): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${this.url}/trocar-cliente`, { clienteId })
      .pipe(switchMap((r) => this.iniciar(r)));
  }

  carregarMe(): Observable<MeResponse> {
    return this.http.get<MeResponse>(`${this.url}/me`).pipe(
      tap((me) => {
        this.me.set(me);
        this.trocaPendente.set(me.usuario.trocaSenhaObrigatoria);
        this.tema.aplicar(me.tema);
      }),
    );
  }

  /**
   * Refresh de voo único. A trava entre abas e a releitura do token dentro dela
   * evitam reapresentar um refresh já consumido (o servidor revogaria a sessão).
   */
  renovar(): Observable<AuthResponse> {
    this.renovacao ??= from(this.comTrava(() => this.chamarRefresh())).pipe(
      finalize(() => (this.renovacao = null)),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.renovacao;
  }

  /** Recupera a sessão no carregamento da aplicação. */
  restaurar(): Promise<unknown> {
    if (!this.temRefresh()) return Promise.resolve();
    return firstValueFrom(
      this.renovar().pipe(
        // O refresh não passa pelo toast global: sem isto a volta ao login seria muda.
        catchError((erro) => {
          const problema = lerProblema(erro);
          if (problema.status !== 401) this.toast.erro(problema.title);
          return throwError(() => erro);
        }),
        switchMap(() => this.carregarMe()),
        catchError((erro) => {
          if (lerProblema(erro).status === 401) this.limpar();
          return of(null);
        }),
      ),
    );
  }

  logout(): Observable<void> {
    const refreshToken = this.armazenamento.ler()?.refreshToken;
    const context = new HttpContext().set(SEM_TOAST, true);
    return this.http.post<void>(`${this.url}/logout`, { refreshToken }, { context }).pipe(
      catchError(() => of(undefined)),
      tap(() => this.limpar()),
      map(() => undefined),
    );
  }

  /** Sessão expirou ou foi revogada no servidor. */
  expirar(): void {
    this.limpar();
    this.toast.info('Sua sessão expirou. Entre novamente.');
    void this.router.navigate(['/login']);
  }

  limpar(): void {
    this.accessToken = null;
    this.armazenamento.apagar();
    this.me.set(null);
    this.trocaPendente.set(false);
  }

  private iniciar(resposta: AuthResponse, manterConectado?: boolean): Observable<AuthResponse> {
    this.guardar(resposta, manterConectado);
    return this.carregarMe().pipe(map(() => resposta));
  }

  private guardar(resposta: AuthResponse, manterConectado?: boolean): void {
    this.accessToken = resposta.accessToken;
    this.trocaPendente.set(resposta.trocaSenhaObrigatoria);
    const sessao: SessaoPersistida = {
      refreshToken: resposta.refreshToken,
      usuarioId: resposta.usuario.id,
      clienteId: resposta.clienteAtivo?.id ?? null,
    };
    this.armazenamento.gravar(sessao, manterConectado);
  }

  private chamarRefresh(): Promise<AuthResponse> {
    const refreshToken = this.armazenamento.ler()?.refreshToken;
    const context = new HttpContext().set(SEM_TOAST, true);
    return firstValueFrom(
      this.http
        .post<AuthResponse>(`${this.url}/refresh`, { refreshToken }, { context })
        .pipe(tap((r) => this.guardar(r))),
    );
  }

  private comTrava<T>(tarefa: () => Promise<T>): Promise<T> {
    const travas = typeof navigator !== 'undefined' ? navigator.locks : undefined;
    return travas ? (travas.request('sc.refresh', tarefa) as Promise<T>) : tarefa();
  }
}
