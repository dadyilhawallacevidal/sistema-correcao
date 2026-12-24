import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { firstValueFrom, throwError } from 'rxjs';
import {
  GESTOR,
  atualizar,
  botao,
  configurarComMock,
  elemento,
  entrar,
  renderizar,
  textoDe,
} from '../../../../../testing/apoio';
import { DesenhoService } from '../../desenho/services/desenho.service';
import { ImportacaoRecente } from '../../services/importacao-recente';
import { TemplatesService } from '../../services/templates.service';
import { EditarNoSistemaComponent } from './editar-no-sistema.component';

describe('EditarNoSistemaComponent', () => {
  beforeEach(async () => {
    configurarComMock();
    await entrar(GESTOR);
  });

  async function montar() {
    const templates = TestBed.inject(TemplatesService);
    await firstValueFrom(templates.cargaInicial({}));
    const todos = await firstValueFrom(templates.listarTodos({ tipo: 'Prova' }));
    const template = await firstValueFrom(
      templates.detalhar(todos.find((t) => t.codigoQr === 33)!.id),
    );
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = await renderizar(EditarNoSistemaComponent, { template });
    return { fixture, template, navegar, tela: fixture.nativeElement as HTMLElement };
  }

  it('takes two clicks to the editor, warning what changes', async () => {
    const { fixture, template, navegar, tela } = await montar();
    botao(tela, 'Editar no sistema').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('A origem muda para Desenho; se o template entrar em uso');
    expect(elemento<HTMLInputElement>(fixture, '[data-teste=recuperar]').checked).toBe(true);
    botao(tela, 'Confirmar').click();
    await atualizar(fixture);
    expect(navegar).toHaveBeenCalledWith(['/templates', template.id, 'desenho']);
    const resumo = TestBed.inject(ImportacaoRecente).retirar(template.id);
    expect(resumo?.recuperados?.textos).toBe(2);
  });

  it('imports only the geometry when the box is cleared', async () => {
    const { fixture, template, tela } = await montar();
    botao(tela, 'Editar no sistema').click();
    await atualizar(fixture);
    elemento<HTMLInputElement>(fixture, '[data-teste=recuperar]').click();
    botao(tela, 'Confirmar').click();
    await atualizar(fixture);
    const desenho = await firstValueFrom(TestBed.inject(DesenhoService).obter(template.id));
    expect(desenho.documento.elementos.some((e) => e.tipo === 'Imagem')).toBe(false);
  });

  it('shows why the server refused and stays', async () => {
    const { fixture, navegar, tela } = await montar();
    vi.spyOn(TestBed.inject(DesenhoService), 'importarDeArquivo').mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 503,
            error: { title: 'Outra importação em andamento.', codigo: 'importacao-em-andamento' },
          }),
      ),
    );
    botao(tela, 'Editar no sistema').click();
    await atualizar(fixture);
    botao(tela, 'Confirmar').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Outra importação em andamento.');
    expect(navegar).not.toHaveBeenCalled();
  });

  it('explains a timeout instead of showing the server title', async () => {
    const { fixture, tela } = await montar();
    vi.spyOn(TestBed.inject(DesenhoService), 'importarDeArquivo').mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 503,
            error: { title: 'x', codigo: 'importacao-expirou' },
          }),
      ),
    );
    botao(tela, 'Editar no sistema').click();
    await atualizar(fixture);
    botao(tela, 'Confirmar').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('demorou demais e foi cancelada; nada mudou');
  });
});
