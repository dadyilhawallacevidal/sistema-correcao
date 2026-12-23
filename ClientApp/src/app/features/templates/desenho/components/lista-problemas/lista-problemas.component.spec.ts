import { TestBed } from '@angular/core/testing';
import { elemento, renderizar, textoDe } from '../../../../../../testing/apoio';
import { EditorDesenho, documentoVazio } from '../../estado/editor-desenho';
import { PALETA } from '../../utils/elementos';
import { ListaProblemasComponent } from './lista-problemas.component';

const item = (chave: string) => PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;

describe('ListaProblemasComponent', () => {
  let editor: EditorDesenho;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [EditorDesenho] });
    editor = TestBed.inject(EditorDesenho);
    editor.carregar(documentoVazio());
    editor.inserir(item('qr'));
    editor.marcarSalvo(editor.documento());
  });

  const problemas = [
    { codigo: 'componente-obrigatorio', mensagem: 'Falta uma grade de questões.', elementoId: null },
    { codigo: 'fora-da-pagina', mensagem: 'Sai da página.', elementoId: 'qr' },
  ];

  it('lists the server problems and asks to select the element', async () => {
    const fixture = await renderizar(ListaProblemasComponent, { problemas });
    const escolhidos: string[] = [];
    fixture.componentInstance.selecionar.subscribe((id) => escolhidos.push(id));
    expect(textoDe(fixture)).toContain('Problemas (2)');
    expect(textoDe(fixture)).toContain('Falta uma grade de questões.');
    elemento<HTMLButtonElement>(fixture, 'li button').click();
    expect(escolhidos).toEqual(['qr']);
  });

  it('warns about a logo that is not available', async () => {
    editor.inserir(item('logo-cliente'));
    const fixture = await renderizar(ListaProblemasComponent, {
      problemas: [],
      logos: { cliente: false, empresa: false },
    });
    expect(textoDe(fixture)).toContain('O logo do cliente não está disponível');
    expect(textoDe(fixture)).not.toContain('da empresa');
    expect(textoDe(fixture)).toContain('alterações não salvas');
  });

  it('says when there is nothing to fix', async () => {
    const fixture = await renderizar(ListaProblemasComponent, { problemas: [] });
    expect(textoDe(fixture)).toContain('Nenhum problema');
  });
});
