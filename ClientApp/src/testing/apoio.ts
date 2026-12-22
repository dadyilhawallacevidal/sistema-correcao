import { provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import { Provider, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { authInterceptor } from '@core/interceptors/auth.interceptor';
import { erroInterceptor } from '@core/interceptors/erro.interceptor';
import { AuthService } from '@core/services/auth.service';
import { routes } from '../app/app.routes';
import { SENHA_MOCK } from '../app/mock/mock-dados';
import { configMock, mockApi, mockInterceptor } from '../app/mock/mock.interceptor';

export const MARINA = 'marina.costa@exemplo.gov.br'; // AdminEmpresa, vários clientes
export const GESTOR = 'gestor@manaus.exemplo'; // AdminCliente, um cliente
export const LEITOR = 'leitor@manaus.exemplo'; // Leitor restrito a uma unidade
export const PLATAFORMA = 'admin@plataforma.exemplo';
export const NOVATO = 'novo@manaus.exemplo'; // troca de senha obrigatória

/** TestBed com as rotas reais e a API mock respondendo de forma síncrona. */
export function configurarComMock(providers: Provider[] = []): void {
  localStorage.clear();
  sessionStorage.clear();
  configMock.atraso = 0;
  mockApi.reiniciar();
  TestBed.configureTestingModule({
    providers: [
      provideRouter(routes, withComponentInputBinding()),
      provideHttpClient(withXhr(), withInterceptors([erroInterceptor, authInterceptor, mockInterceptor])),
      ...providers,
    ],
  });
}

export async function entrar(email: string = MARINA, clienteId?: string): Promise<AuthService> {
  const auth = TestBed.inject(AuthService);
  await firstValueFrom(
    auth.login({ email, senha: SENHA_MOCK, dominio: 'inoveideiasesolucoes.com.br', manterConectado: false }),
  );
  if (clienteId) await firstValueFrom(auth.trocarCliente(clienteId));
  return auth;
}

export async function renderizar<T>(componente: Type<T>, entradas: Record<string, unknown> = {}): Promise<ComponentFixture<T>> {
  const fixture = TestBed.createComponent(componente);
  for (const [nome, valor] of Object.entries(entradas)) fixture.componentRef.setInput(nome, valor);
  await atualizar(fixture);
  return fixture;
}

export async function atualizar(fixture: ComponentFixture<unknown>): Promise<void> {
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
}

export const textoDe = (fixture: ComponentFixture<unknown>): string =>
  (fixture.nativeElement as HTMLElement).textContent ?? '';

export function elemento<T extends Element = HTMLElement>(fixture: ComponentFixture<unknown>, seletor: string): T {
  const achado = (fixture.nativeElement as HTMLElement).querySelector<T>(seletor);
  if (!achado) throw new Error(`Elemento não encontrado: ${seletor}`);
  return achado;
}

export function botao(raiz: HTMLElement, rotulo: string): HTMLButtonElement {
  const achado = [...raiz.querySelectorAll('button')].find((b) => b.textContent?.trim() === rotulo);
  if (!achado) throw new Error(`Botão não encontrado: ${rotulo}`);
  return achado;
}
