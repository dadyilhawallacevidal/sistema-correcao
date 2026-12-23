import { TestBed } from '@angular/core/testing';
import { DialogoService } from '@shared/services/dialogo.service';
import {
  GESTOR,
  atualizar,
  configurarComMock,
  elemento,
  entrar,
  renderizar,
  textoDe,
} from '../../../../../../testing/apoio';
import { IDS_PILOTO } from '../../../../../mock/piloto/base';
import { DesenhoResponse } from '../../../models/desenho.model';
import { EditorDesenho, documentoVazio } from '../../estado/editor-desenho';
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

  it('shows why the server refused', async () => {
    const { fixture } = await montar(7);
    elemento<HTMLButtonElement>(fixture, 'button[data-origem="34"]').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('alterado por outra pessoa');
  });
});
