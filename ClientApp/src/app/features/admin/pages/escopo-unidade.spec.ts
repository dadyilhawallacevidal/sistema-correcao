import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { GESTOR, MARINA, botao, configurarComMock, elemento, entrar, renderizar, textoDe } from '../../../../testing/apoio';
import { IDS } from '../../../mock/mock-dados';
import { UsuariosService } from '../services/admin.services';
import { UnidadesComponent } from './unidades/unidades.component';
import { UsuarioFormComponent } from './usuario-form/usuario-form.component';
import { UsuariosComponent } from './usuarios/usuarios.component';

describe('client admin restricted to a unit', () => {
  beforeEach(async () => {
    configurarComMock();
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await entrar(MARINA, IDS.manaus);
    await firstValueFrom(TestBed.inject(UsuariosService).vincular(IDS.gestor, IDS.manaus, IDS.monteAlegre));
    await entrar(GESTOR);
  });

  const rotulos = (raiz: HTMLElement) => [...raiz.querySelectorAll('button')].map((b) => b.textContent?.trim());

  for (const [nome, componente, novo] of [
    ['users', UsuariosComponent, '+ Novo usuário'],
    ['units', UnidadesComponent, '+ Nova unidade'],
  ] as const) {
    it(`offers no write on the ${nome} list and says why`, async () => {
      const fixture = await renderizar<unknown>(componente);
      const raiz = fixture.nativeElement as HTMLElement;
      expect(botao(raiz, novo).disabled).toBe(true);
      expect(botao(raiz, novo).title).toContain('restrito a uma unidade');
      expect(rotulos(raiz)).toContain('Ver');
      for (const escrita of ['Editar', 'Desativar', 'Redefinir senha']) expect(rotulos(raiz)).not.toContain(escrita);
    });
  }

  it('opens a user read only, links included', async () => {
    const fixture = await renderizar(UsuarioFormComponent, { id: IDS.pedro });
    expect(elemento<HTMLInputElement>(fixture, '#campo-nome').disabled).toBe(true);
    for (const escrita of ['Salvar', 'Salvar acesso', 'Remover']) {
      expect(rotulos(fixture.nativeElement)).not.toContain(escrita);
    }
    expect(textoDe(fixture)).toContain('restrito a uma unidade');
  });

  it('gets 403 from the mock on user writes, like the API', async () => {
    await expect(firstValueFrom(TestBed.inject(UsuariosService).redefinirSenha(IDS.pedro))).rejects.toMatchObject({
      status: 403,
    });
  });
});
