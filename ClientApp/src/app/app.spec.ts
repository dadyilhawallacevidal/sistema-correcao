import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { bootstrapApplication } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { authInterceptor } from '@core/interceptors/auth.interceptor';
import { erroInterceptor } from '@core/interceptors/erro.interceptor';
import { configurarComMock, entrar } from '../testing/apoio';
import { App } from './app';
import { appConfig } from './app.config';
import { IDS } from './mock/mock-dados';
import { mockInterceptor } from './mock/mock.interceptor';

describe('App', () => {
  beforeEach(() => configurarComMock());

  it('renders the root with toast and dialog hosts', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('app-toasts')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('app-dialogo')).not.toBeNull();
  });

  it('boots with the real app config and lands on the login', async () => {
    TestBed.resetTestingModule();
    const raiz = document.body.appendChild(document.createElement('app-root'));
    const app = await bootstrapApplication(App, {
      providers: [
        ...appConfig.providers,
        provideHttpClient(withInterceptors([erroInterceptor, authInterceptor, mockInterceptor])),
      ],
    });
    await app.whenStable();
    await new Promise((r) => setTimeout(r, 100));
    expect(app.injector.get(Router).url).toContain('/login');
    expect(raiz.querySelector('app-login-cartao')).not.toBeNull();
    app.destroy();
    raiz.remove();
  });

  it('renders the shell with menu, active client and theme, and navigates the admin area', async () => {
    await entrar(undefined, IDS.seducpa);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/dashboard');
    harness.detectChanges();
    const tela = harness.fixture.nativeElement as HTMLElement;

    expect(tela.querySelector('[data-teste=cliente]')?.textContent).toContain('SEDUC-PA');
    expect(tela.querySelector('[data-teste=empresa]')?.textContent).toContain('Inove');
    expect(tela.querySelectorAll('app-sidebar a.item').length).toBe(4);
    expect(tela.querySelectorAll('app-sidebar .breve').length).toBeGreaterThan(5);
    expect(document.documentElement.style.getPropertyValue('--brand-primary')).toBe('#5B1D3A');

    tela.querySelector<HTMLAnchorElement>('a[href="/admin/usuarios"]')!.click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(TestBed.inject(Router).url).toBe('/admin/usuarios');
    expect(tela.querySelector('app-header .titulo')?.textContent).toContain('Usuários e perfis');
  });
});
