import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { DialogoService } from '@shared/services/dialogo.service';
import { GESTOR, LEITOR, MARINA, PLATAFORMA, atualizar, botao, configurarComMock, elemento, entrar, renderizar, textoDe } from '../../../../testing/apoio';
import { IDS } from '../../../mock/mock-dados';
import { ClienteFormComponent } from './cliente-form/cliente-form.component';
import { ClientesComponent } from './clientes/clientes.component';
import { EmpresaFormComponent } from './empresa-form/empresa-form.component';
import { EmpresasComponent } from './empresas/empresas.component';
import { UnidadeFormComponent } from './unidade-form/unidade-form.component';
import { UnidadesComponent } from './unidades/unidades.component';
import { UsuarioFormComponent } from './usuario-form/usuario-form.component';
import { UsuariosComponent } from './usuarios/usuarios.component';

describe('admin pages', () => {
  beforeEach(() => {
    configurarComMock();
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  const preencher = (campo: HTMLInputElement | HTMLSelectElement, valor: string) => {
    campo.value = valor;
    campo.dispatchEvent(new Event(campo instanceof HTMLSelectElement ? 'change' : 'input'));
  };
  const enviar = (raiz: HTMLElement) => botao(raiz, 'Salvar').click();

  it('EmpresasComponent lists only the own company to a company admin', async () => {
    await entrar(MARINA);
    const fixture = await renderizar(EmpresasComponent);
    expect(textoDe(fixture)).toContain('Inove Ideias e Soluções');
    expect(textoDe(fixture)).not.toContain('Educa+');
    expect(textoDe(fixture)).not.toContain('Nova empresa');
  });

  it('EmpresaFormComponent creates a company and shows the temporary password once', async () => {
    await entrar(PLATAFORMA);
    const fixture = await renderizar(EmpresaFormComponent);
    preencher(elemento(fixture, '#campo-nome'), 'Nova Avaliadora');
    preencher(elemento(fixture, '#campo-administrador-nome'), 'Admin Nova');
    preencher(elemento(fixture, '#campo-administrador-email'), 'admin@nova.exemplo');
    enviar(fixture.nativeElement);

    const dialogo = TestBed.inject(DialogoService).atual();
    expect(dialogo?.segredo).toMatch(/^Tmp-/);
    dialogo!.responder(true);
  });

  it('EmpresaFormComponent loads an existing company with theme and logo', async () => {
    await entrar(MARINA);
    const fixture = await renderizar(EmpresaFormComponent, { id: IDS.inove });
    expect(elemento<HTMLInputElement>(fixture, '#campo-nome').value).toBe('Inove Ideias e Soluções');
    expect(elemento<HTMLInputElement>(fixture, '#tema-corPrimaria').value).toBe('#17275B');
    expect(elemento<HTMLInputElement>(fixture, '#campo-slug').disabled).toBe(true);
    expect(textoDe(fixture)).toContain('Enviar logo');
  });

  it('ClientesComponent paginates and searches', async () => {
    await entrar(MARINA);
    const fixture = await renderizar(ClientesComponent);
    expect(textoDe(fixture)).toContain('Mostrando 1–4 de 4');
    preencher(elemento(fixture, '#consulta-busca'), 'boa vista');
    await new Promise((r) => setTimeout(r, 350));
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Mostrando 1–1 de 1');
  });

  it('ClienteFormComponent inherits the company theme and rejects low contrast', async () => {
    await entrar(MARINA);
    const fixture = await renderizar(ClienteFormComponent, { id: IDS.manaus });
    const primaria = elemento<HTMLInputElement>(fixture, '#tema-corPrimaria');
    expect(primaria.value).toBe('');
    expect(primaria.placeholder).toBe('#17275B');
    preencher(primaria, '#FFFF00');
    enviar(fixture.nativeElement);
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Contraste com texto branco abaixo de 4,5:1.');
  });

  it('UnidadesComponent pages the units of the active client', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(UnidadesComponent);
    expect(textoDe(fixture)).toContain('Mostrando 1–20 de 28');
    botao(fixture.nativeElement, 'Próxima').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Mostrando 21–28 de 28');
    expect(textoDe(fixture)).not.toContain('Ver-o-Peso');
  });

  it('UnidadesComponent asks for a client when none is active', async () => {
    await entrar(MARINA);
    const fixture = await renderizar(UnidadesComponent);
    expect(textoDe(fixture)).toContain('Selecione o cliente ativo');
  });

  it('UnidadeFormComponent shows the server conflict and saves a valid unit', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(UnidadeFormComponent);
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    preencher(elemento(fixture, '#campo-nome'), 'E.M. Nova Cidade');
    preencher(elemento(fixture, '#campo-codigoInep'), '13045600');
    enviar(fixture.nativeElement);
    expect(navegar).not.toHaveBeenCalled();

    preencher(elemento(fixture, '#campo-codigoInep'), '13049999');
    enviar(fixture.nativeElement);
    expect(navegar).toHaveBeenCalledWith(['/admin/unidades']);
  });

  it('UnidadeFormComponent is read only for a unit scoped reader', async () => {
    await entrar(LEITOR);
    const fixture = await renderizar(UnidadeFormComponent, { id: IDS.monteAlegre });
    expect(elemento<HTMLInputElement>(fixture, '#campo-nome').disabled).toBe(true);
    expect(textoDe(fixture)).not.toContain('Salvar');
  });

  it('UsuariosComponent resets a password and shows it once', async () => {
    await entrar(MARINA);
    const fixture = await renderizar(UsuariosComponent);
    expect(textoDe(fixture)).toContain('Mostrando 1–20 de');
    const linha = [...(fixture.nativeElement as HTMLElement).querySelectorAll('tr')].find((tr) =>
      tr.textContent?.includes('gestor@manaus.exemplo'),
    )!;
    botao(linha, 'Redefinir senha').click();
    const dialogos = TestBed.inject(DialogoService);
    dialogos.atual()!.responder(true);
    await new Promise((r) => setTimeout(r));
    expect(dialogos.atual()?.segredo).toMatch(/^Tmp-/);
    dialogos.atual()!.responder(true);
  });

  it('UsuarioFormComponent creates a reader linked to the active client', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(UsuarioFormComponent);
    preencher(elemento(fixture, '#campo-nome'), 'Rosa Silveira');
    preencher(elemento(fixture, '#campo-email'), 'rosa@manaus.exemplo');
    const perfil = elemento<HTMLSelectElement>(fixture, '#campo-perfil');
    expect(perfil.textContent).not.toContain('Administrador da empresa');
    preencher(perfil, [...perfil.options].find((o) => o.textContent?.trim() === 'Leitor')!.value);
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Acesso inicial');
    enviar(fixture.nativeElement);
    expect(TestBed.inject(DialogoService).atual()?.segredo).toMatch(/^Tmp-/);
  });

  it('UsuarioFormComponent manages the client links of an existing user', async () => {
    await entrar(MARINA);
    const fixture = await renderizar(UsuarioFormComponent, { id: IDS.pedro });
    expect(textoDe(fixture)).toContain('Clientes com acesso');
    const linhas = () => fixture.nativeElement.querySelectorAll('app-usuario-vinculos tbody tr').length;
    expect(linhas()).toBe(2);
    botao(elemento(fixture, 'app-usuario-vinculos tbody tr'), 'Remover').click();
    TestBed.inject(DialogoService).atual()!.responder(true);
    await new Promise((r) => setTimeout(r));
    await atualizar(fixture);
    expect(linhas()).toBe(1);
  });
});
