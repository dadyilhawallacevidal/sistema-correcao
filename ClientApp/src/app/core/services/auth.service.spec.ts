import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { GESTOR, LEITOR, configurarComMock, entrar } from '../../../testing/apoio';
import { IDS } from '../../mock/mock-dados';
import { AuthService } from './auth.service';
import { CHAVE_SESSAO, SessaoStorageService } from './sessao-storage.service';

describe('AuthService', () => {
  beforeEach(() => configurarComMock());

  it('logs in, loads /me and applies the tenant theme', async () => {
    const auth = await entrar(GESTOR);
    expect(auth.autenticado()).toBe(true);
    expect(auth.me()?.clienteAtivo?.id).toBe(IDS.manaus);
    expect(document.documentElement.style.getPropertyValue('--brand-primary')).toBe('#17275B');
  });

  it('asks a company user with several clients to choose, without forcing admins', async () => {
    const auth = await entrar();
    expect(auth.me()?.clienteAtivo).toBeNull();
    expect(auth.precisaSelecionarCliente()).toBe(false);
    expect(auth.me()?.clientesDisponiveis.length).toBe(4);
  });

  it('switches the active client and keeps the unit scope', async () => {
    const auth = await entrar(LEITOR);
    expect(auth.me()?.unidadeAtiva?.nome).toBe('E.M. Monte Alegre');
    await expect(firstValueFrom(auth.trocarCliente(IDS.seducpa))).rejects.toMatchObject({ status: 403 });
  });

  it('keeps the refresh token in sessionStorage unless asked to stay signed in', async () => {
    await entrar(GESTOR);
    expect(sessionStorage.getItem(CHAVE_SESSAO)).not.toBeNull();
    expect(localStorage.getItem(CHAVE_SESSAO)).toBeNull();
    const armazenamento = TestBed.inject(SessaoStorageService);
    armazenamento.gravar(armazenamento.ler()!, true);
    expect(sessionStorage.getItem(CHAVE_SESSAO)).toBeNull();
    armazenamento.gravar(armazenamento.ler()!);
    expect(localStorage.getItem(CHAVE_SESSAO)).not.toBeNull();
  });

  it('rotates the refresh token once for concurrent callers', async () => {
    const auth = await entrar(GESTOR);
    const antes = TestBed.inject(SessaoStorageService).ler()!.refreshToken;
    const [a, b] = await Promise.all([firstValueFrom(auth.renovar()), firstValueFrom(auth.renovar())]);
    expect(a.refreshToken).toBe(b.refreshToken);
    expect(a.refreshToken).not.toBe(antes);
  });

  it('restores the session from the stored refresh token and clears it when rejected', async () => {
    const auth = await entrar(GESTOR);
    auth.me.set(null);
    await auth.restaurar();
    expect(auth.autenticado()).toBe(true);

    TestBed.inject(SessaoStorageService).gravar({ refreshToken: 'r1_invalido', usuarioId: 'x', clienteId: null });
    await auth.restaurar();
    expect(auth.autenticado()).toBe(false);
    expect(auth.temRefresh()).toBe(false);
  });

  it('logs out and forgets the tokens', async () => {
    const auth: AuthService = await entrar(GESTOR);
    await firstValueFrom(auth.logout());
    expect(auth.token()).toBeNull();
    expect(auth.temRefresh()).toBe(false);
  });
});
