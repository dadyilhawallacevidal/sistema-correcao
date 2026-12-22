import { HttpClient, HttpContext, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { FORMULARIO } from '@shared/forms/envio';
import { ToastService } from '@shared/services/toast.service';
import { AuthService } from '../services/auth.service';
import { CHAVE_SESSAO } from '../services/sessao-storage.service';
import { authInterceptor } from './auth.interceptor';
import { erroInterceptor } from './erro.interceptor';

const resposta = (accessToken: string) => ({
  accessToken,
  refreshToken: 'r2',
  trocaSenhaObrigatoria: false,
  usuario: { id: 'u' },
  clienteAtivo: null,
});
const problema = (status: number, codigo: string) => [{ codigo, title: `erro ${codigo}` }, { status, statusText: 'x' }] as const;

describe('HTTP interceptors', () => {
  let http: HttpClient;
  let servidor: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    sessionStorage.setItem(CHAVE_SESSAO, JSON.stringify({ refreshToken: 'r1', usuarioId: 'u', clienteId: null }));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([erroInterceptor, authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    servidor = TestBed.inject(HttpTestingController);
  });

  afterEach(() => servidor.verify());

  it('refreshes once on 401 and replays the request with the new token', async () => {
    let corpo: unknown;
    http.get('/api/v1/unidades').subscribe((r) => (corpo = r));
    servidor.expectOne('/api/v1/unidades').flush(...problema(401, 'nao-autenticado'));
    await Promise.resolve();
    const refresh = servidor.expectOne('/api/v1/auth/refresh');
    expect(refresh.request.body).toEqual({ refreshToken: 'r1' });
    refresh.flush(resposta('novo'));
    await new Promise((r) => setTimeout(r));
    const repetida = servidor.expectOne('/api/v1/unidades');
    expect(repetida.request.headers.get('Authorization')).toBe('Bearer novo');
    repetida.flush({ ok: true });
    expect(corpo).toEqual({ ok: true });
  });

  it('goes back to the login when the refresh is rejected', async () => {
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    let falhou = false;
    http.get('/api/v1/unidades').subscribe({ error: () => (falhou = true) });
    servidor.expectOne('/api/v1/unidades').flush(...problema(401, 'nao-autenticado'));
    await Promise.resolve();
    servidor.expectOne('/api/v1/auth/refresh').flush(...problema(401, 'refresh-invalido'));
    await new Promise((r) => setTimeout(r));
    expect(falhou).toBe(true);
    expect(navegar).toHaveBeenCalledWith(['/login']);
    expect(TestBed.inject(AuthService).temRefresh()).toBe(false);
  });

  it('does not refresh on a wrong current password', () => {
    http.post('/api/v1/auth/trocar-senha', {}).subscribe({ error: () => undefined });
    servidor.expectOne('/api/v1/auth/trocar-senha').flush(...problema(401, 'credenciais-invalidas'));
  });

  it('redirects on forced password change and missing client', () => {
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    http.get('/api/v1/a').subscribe({ error: () => undefined });
    servidor.expectOne('/api/v1/a').flush(...problema(403, 'troca-senha-obrigatoria'));
    expect(navegar).toHaveBeenLastCalledWith(['/trocar-senha']);
    http.get('/api/v1/b').subscribe({ error: () => undefined });
    servidor.expectOne('/api/v1/b').flush(...problema(403, 'cliente-ativo-obrigatorio'));
    expect(navegar).toHaveBeenLastCalledWith(['/selecionar-cliente']);
  });

  it('shows ProblemDetails as a toast, except field validation of a form', () => {
    const toasts = TestBed.inject(ToastService);
    const context = new HttpContext().set(FORMULARIO, true);
    http.post('/api/v1/a', {}, { context }).subscribe({ error: () => undefined });
    servidor
      .expectOne('/api/v1/a')
      .flush({ codigo: 'validacao', title: 't', errors: { nome: ['x'] } }, { status: 400, statusText: 'x' });
    expect(toasts.toasts().length).toBe(0);
    http.post('/api/v1/b', {}).subscribe({ error: () => undefined });
    servidor.expectOne('/api/v1/b').flush(...problema(409, 'duplicado'));
    expect(toasts.toasts()[0].mensagem).toContain('erro duplicado');
  });

  it('shows the field messages of a 400 that no form is handling', () => {
    http.put('/api/v1/a', {}).subscribe({ error: () => undefined });
    servidor
      .expectOne('/api/v1/a')
      .flush({ codigo: 'validacao', title: 'Inválido.', errors: { arquivo: ['Imagem corrompida.'] } }, { status: 400, statusText: 'x' });
    expect(TestBed.inject(ToastService).toasts()[0].mensagem).toBe('Inválido. Imagem corrompida.');
  });

  it('reports a server failure that happens during the refresh', async () => {
    let status = 0;
    http.get('/api/v1/unidades').subscribe({ error: (e) => (status = e.status) });
    servidor.expectOne('/api/v1/unidades').flush(...problema(401, 'nao-autenticado'));
    await Promise.resolve();
    servidor.expectOne('/api/v1/auth/refresh').flush(...problema(500, 'erro-interno'));
    await new Promise((r) => setTimeout(r));
    expect(status).toBe(500);
    expect(TestBed.inject(ToastService).toasts()[0].mensagem).toContain('erro erro-interno');
  });
});
