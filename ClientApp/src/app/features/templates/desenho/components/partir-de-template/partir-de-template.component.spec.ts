import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { throwError } from 'rxjs';
import { DialogoService } from '@shared/services/dialogo.service';
import {
  GESTOR,
  atualizar,
  botao,
  configurarComMock,
  elemento,
  entrar,
  renderizar,
  textoDe,
} from '../../../../../../testing/apoio';
import { IDS_PILOTO } from '../../../../../mock/piloto/base';
import { DesenhoResponse } from '../../../models/desenho.model';
import { TemplatesService } from '../../../services/templates.service';
import { EditorDesenho, documentoVazio } from '../../estado/editor-desenho';
import { DesenhoService } from '../../services/desenho.service';
import { PALETA } from '../../utils/elementos';
import { PartirDeTemplateComponent } from './partir-de-template.component';

const id = IDS_PILOTO.templateDesenhado;
const qr = PALETA[0].itens[0];

describe('PartirDeTemplateComponent', () => {
  let editor: EditorDesenho;

  beforeEach(async () => {
    configurarComMock([EditorDesenho]);
    await entrar(GESTOR);
    editor = TestBed.inject(EditorDesenho);
    editor.carregar(documentoVazio());
  });

  async function montar(revisao = 0) {
    const fixture = await renderizar(PartirDeTemplateComponent, { templateId: id, revisao });
    const importados: DesenhoResponse[] = [];
    fixture.componentInstance.importado.subscribe((r) => importados.push(r));
    return { fixture, importados };
  }

  it('lists only templates with a drawing or a published layout and imports at once', async () => {
    const { fixture, importados } = await montar();
    expect(textoDe(fixture)).toContain('34 · Objetiva 44');
    expect(textoDe(fixture)).not.toContain('Objetiva 20');
    elemento<HTMLButtonElement>(fixture, 'button[data-origem="34"]').click();
    await atualizar(fixture);
    expect(importados[0]).toMatchObject({ revisao: 1, importado: true });
    expect(TestBed.inject(DialogoService).atual()).toBeNull();
  });

  it('asks to recover the content unless the box is cleared', async () => {
    const importar = vi.spyOn(TestBed.inject(DesenhoService), 'importarDe');
    const { fixture } = await montar();
    elemento<HTMLInputElement>(fixture, '[data-teste=recuperar]').click();
    elemento<HTMLButtonElement>(fixture, 'button[data-origem="34"]').click();
    await atualizar(fixture);
    expect(importar.mock.calls[0][2]).toEqual({ revisao: 0, recuperarConteudo: false });
  });

  it('confirms before replacing a drawing that has components', async () => {
    editor.inserir(qr);
    const { fixture, importados } = await montar();
    const botao = elemento<HTMLButtonElement>(fixture, 'button[data-origem="34"]');
    botao.click();
    const dialogos = TestBed.inject(DialogoService);
    expect(dialogos.atual()!.mensagem).toContain('será substituído');
    dialogos.atual()!.responder(false);
    await atualizar(fixture);
    expect(importados).toHaveLength(0);
    botao.click();
    dialogos.atual()!.responder(true);
    await atualizar(fixture);
    expect(importados).toHaveLength(1);
  });

  it('shows a failure to list the templates and tries again', async () => {
    vi.spyOn(TestBed.inject(TemplatesService), 'listarTodos').mockReturnValueOnce(
      throwError(
        () => new HttpErrorResponse({ status: 500, error: { title: 'Falha ao listar.' } }),
      ),
    );
    const { fixture } = await montar();
    expect(textoDe(fixture)).toContain('Falha ao listar.');
    expect(textoDe(fixture)).not.toContain('Carregando…');
    botao(fixture.nativeElement, 'Tentar novamente').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).not.toContain('Falha ao listar.');
    expect(textoDe(fixture)).toContain('34 · Objetiva 44');
  });

  it('shows why the server refused', async () => {
    const { fixture } = await montar(7);
    elemento<HTMLButtonElement>(fixture, 'button[data-origem="34"]').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('alterado por outra pessoa');
  });

  it('explains a timeout of the import', async () => {
    vi.spyOn(TestBed.inject(DesenhoService), 'importarDe').mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 503,
            error: { title: 'x', codigo: 'importacao-expirou' },
          }),
      ),
    );
    const { fixture, importados } = await montar();
    elemento<HTMLButtonElement>(fixture, 'button[data-origem="34"]').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('demorou demais e foi cancelada; nada mudou');
    expect(importados).toEqual([]);
  });
});
