import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { AuthService } from '@core/services/auth.service';
import { GESTOR, LEITOR, NOVATO, atualizar, botao, configurarComMock, elemento, entrar, renderizar, textoDe } from '../../../../testing/apoio';
import { SENHA_MOCK } from '../../../mock/mock-dados';
import { LoginComponent } from './login/login.component';
import { SelecionarClienteComponent } from './selecionar-cliente/selecionar-cliente.component';
import { TrocarSenhaComponent } from './trocar-senha/trocar-senha.component';

describe('auth pages', () => {
  let navegar: ReturnType<typeof vi.spyOn>;
  let navegarUrl: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    configurarComMock();
    sessionStorage.setItem('sc.dominio', 'manaus.correcao.inove.app');
    const router = TestBed.inject(Router);
    navegar = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    navegarUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
  });

  const preencher = (campo: HTMLInputElement, valor: string) => {
    campo.value = valor;
    campo.dispatchEvent(new Event('input'));
  };

  it('LoginComponent shows the identity of the domain and signs in', async () => {
    const fixture = await renderizar(LoginComponent);
    expect(textoDe(fixture)).toContain('SEMED Manaus');
    expect(textoDe(fixture)).toContain('Inove Ideias e Soluções');

    preencher(elemento(fixture, '#campo-email'), GESTOR);
    preencher(elemento(fixture, '#campo-senha'), SENHA_MOCK);
    elemento<HTMLButtonElement>(fixture, 'button[type=submit]').click();

    expect(TestBed.inject(AuthService).autenticado()).toBe(true);
    expect(navegarUrl).toHaveBeenCalledWith('/dashboard');
  });

  it('LoginComponent shows field errors and a generic credential error', async () => {
    const fixture = await renderizar(LoginComponent);
    elemento<HTMLButtonElement>(fixture, 'button[type=submit]').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Campo obrigatório.');

    preencher(elemento(fixture, '#campo-email'), GESTOR);
    preencher(elemento(fixture, '#campo-senha'), 'errada');
    elemento<HTMLButtonElement>(fixture, 'button[type=submit]').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('E-mail ou senha inválidos.');
  });

  it('TrocarSenhaComponent replaces the temporary password', async () => {
    const auth = await entrar(NOVATO);
    const fixture = await renderizar(TrocarSenhaComponent);
    expect(textoDe(fixture)).toContain('Defina uma senha própria');

    preencher(elemento(fixture, '#campo-senhaAtual'), SENHA_MOCK);
    preencher(elemento(fixture, '#campo-novaSenha'), 'Outra-Senha-2026');
    preencher(elemento(fixture, '#campo-confirmacao'), 'Outra-Senha-2026');
    elemento<HTMLButtonElement>(fixture, 'button[type=submit]').click();

    expect(auth.trocaPendente()).toBe(false);
    expect(navegar).toHaveBeenCalledWith(['/dashboard']);
  });

  it('SelecionarClienteComponent lists the clients and switches', async () => {
    const auth = await entrar();
    const fixture = await renderizar(SelecionarClienteComponent);
    expect(fixture.nativeElement.querySelectorAll('.cliente').length).toBe(4);
    botao(fixture.nativeElement, 'Sair');
    [...fixture.nativeElement.querySelectorAll('.cliente')].find((c) => c.textContent.includes('SEDUC-PA')).click();
    expect(auth.me()?.clienteAtivo?.nome).toBe('SEDUC-PA');
    expect(navegar).toHaveBeenCalledWith(['/dashboard']);
  });

  it('SelecionarClienteComponent leaves when there is only one client', async () => {
    await entrar(LEITOR);
    await renderizar(SelecionarClienteComponent);
    expect(navegar).toHaveBeenCalledWith(['/dashboard']);
  });
});
