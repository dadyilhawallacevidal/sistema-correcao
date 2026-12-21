import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { GESTOR, LEITOR, NOVATO, configurarComMock, entrar } from '../../../testing/apoio';

describe('route guards', () => {
  beforeEach(() => configurarComMock());

  const irPara = async (url: string) => {
    await (await RouterTestingHarness.create()).navigateByUrl(url);
    return TestBed.inject(Router).url;
  };

  it('sends anonymous users to the login, keeping the destination', async () => {
    expect(await irPara('/admin/usuarios')).toBe('/login?retorno=%2Fadmin%2Fusuarios');
  });

  it('blocks profiles below the minimum', async () => {
    await entrar(LEITOR);
    expect(await irPara('/admin/usuarios')).toBe('/dashboard');
  });

  it('keeps a client admin out of company screens', async () => {
    await entrar(GESTOR);
    expect(await irPara('/admin/empresas')).toBe('/dashboard');
  });

  it('forces the password change before anything else', async () => {
    await entrar(NOVATO);
    expect(await irPara('/dashboard')).toBe('/trocar-senha');
  });
});
