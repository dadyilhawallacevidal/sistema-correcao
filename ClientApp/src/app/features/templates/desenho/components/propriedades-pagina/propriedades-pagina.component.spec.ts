import { TestBed } from '@angular/core/testing';
import {
  atualizar,
  botao,
  configurarComMock,
  elemento,
  renderizar,
  textoDe,
} from '../../../../../../testing/apoio';
import { EditorDesenho, documentoVazio } from '../../estado/editor-desenho';
import { ImagensDoEditor } from '../../estado/imagens-do-editor';
import { PropriedadesPaginaComponent } from './propriedades-pagina.component';

describe('PropriedadesPaginaComponent', () => {
  let editor: EditorDesenho;

  beforeEach(() => {
    configurarComMock([EditorDesenho, ImagensDoEditor]);
    editor = TestBed.inject(EditorDesenho);
    editor.carregar(documentoVazio());
  });

  const escolher = async (
    fixture: Parameters<typeof elemento>[0],
    seletor: string,
    valor: string,
  ) => {
    const campo = elemento<HTMLInputElement>(fixture, seletor);
    campo.value = valor;
    campo.dispatchEvent(
      new Event(campo.tagName === 'SELECT' ? 'change' : 'input', { bubbles: true }),
    );
    campo.dispatchEvent(new Event('change', { bubbles: true }));
    await atualizar(fixture as never);
  };

  it('sets a color background, warns when dark and undoes it', async () => {
    const fixture = await renderizar(PropriedadesPaginaComponent);
    fixture.componentInstance.formularioDoFundo().controls['tipo'].setValue('cor');
    fixture.componentInstance.aplicarFundo();
    await atualizar(fixture);
    expect(editor.documento().pagina.fundo).toEqual({ tipo: 'cor', cor: '#f5f5f5' });
    await escolher(fixture, '[data-teste=cor-do-fundo]', '#333333');
    expect(editor.documento().pagina.fundo?.cor).toBe('#333333');
    expect(textoDe(fixture)).toContain('escura demais');
    editor.desfazer();
    editor.desfazer();
    await atualizar(fixture);
    expect(editor.documento().pagina.fundo).toBeUndefined();
  });

  it('asks for the picture before writing an image background', async () => {
    const fixture = await renderizar(PropriedadesPaginaComponent);
    fixture.componentInstance.formularioDoFundo().controls['tipo'].setValue('imagem');
    fixture.componentInstance.aplicarFundo();
    await atualizar(fixture);
    expect(editor.documento().pagina.fundo).toBeUndefined();
    expect(editor.podeDesfazer()).toBe(false);
    expect(textoDe(fixture)).toContain('Enviar imagem');
  });

  it('edits and removes the watermark', async () => {
    editor.definirMarcaDagua({ imagemId: 'a', opacidade: 0.15, escala: 50, rotacao: 0 });
    const fixture = await renderizar(PropriedadesPaginaComponent);
    fixture.componentInstance.formularioDaMarca()!.controls['rotacao'].setValue(-30);
    fixture.componentInstance.aplicarMarca();
    expect(editor.documento().pagina.marcaDagua?.rotacao).toBe(-30);
    await atualizar(fixture);
    botao(fixture.nativeElement, 'Remover marca').click();
    expect(editor.documento().pagina.marcaDagua).toBeUndefined();
  });

  it('keeps history and saved state when another picture is refused', async () => {
    editor.definirMarcaDagua({ imagemId: 'a', opacidade: 0.15, escala: 50, rotacao: 0 });
    editor.marcarSalvo(editor.documento());
    editor.definirFundo({ tipo: 'cor', cor: '#eeeeee' });
    editor.desfazer();
    const salvo = editor.documento();
    const fixture = await renderizar(PropriedadesPaginaComponent);
    const aplicar = vi.spyOn(fixture.componentInstance, 'aplicarMarca');
    botao(fixture.nativeElement, 'Trocar imagem da marca').click();
    await atualizar(fixture);
    const campo = elemento<HTMLInputElement>(fixture, '[data-bloco=marca] input[type=file]');
    const gif = new File(['x'], 'animacao.gif', { type: 'image/gif' });
    Object.defineProperty(campo, 'files', { configurable: true, value: [gif] });
    campo.dispatchEvent(new Event('change', { bubbles: true }));
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('animacao.gif: tipo não aceito.');
    expect(aplicar).not.toHaveBeenCalled();
    expect(editor.documento()).toBe(salvo);
    expect(editor.alterado()).toBe(false);
    expect(editor.podeRefazer()).toBe(true);
  });
});
