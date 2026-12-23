import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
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
import { EditorDesenho, documentoVazio } from '../../estado/editor-desenho';
import { ImagensDoEditor } from '../../estado/imagens-do-editor';
import { DesenhoService } from '../../services/desenho.service';
import { ImagensDoTemplateComponent } from './imagens-do-template.component';

const id = IDS_PILOTO.templateDesenhado;

const png = () => {
  const b = new Uint8Array(32);
  b.set([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]);
  new DataView(b.buffer).setUint32(16, 800);
  new DataView(b.buffer).setUint32(20, 400);
  return new File([b], 'logo.png', { type: 'image/png' });
};

describe('ImagensDoTemplateComponent', () => {
  let editor: EditorDesenho;
  let imagens: ImagensDoEditor;

  beforeEach(async () => {
    configurarComMock([EditorDesenho, ImagensDoEditor]);
    URL.createObjectURL = () => 'blob:imagem';
    URL.revokeObjectURL = () => undefined;
    await entrar(GESTOR);
    editor = TestBed.inject(EditorDesenho);
    editor.carregar(documentoVazio());
    imagens = TestBed.inject(ImagensDoEditor);
  });

  const escolher = (fixture: Parameters<typeof elemento>[0], arquivo: File) => {
    const campo = elemento<HTMLInputElement>(fixture, 'input[type=file]');
    Object.defineProperty(campo, 'files', { configurable: true, value: [arquivo] });
    campo.dispatchEvent(new Event('change'));
  };

  /** A leitura do arquivo pelo mock é assíncrona. */
  const assentar = async (fixture: Parameters<typeof atualizar>[0]) => {
    for (let i = 0; i < 5; i++) {
      await new Promise((resolver) => setTimeout(resolver));
      await atualizar(fixture);
    }
  };

  it('sends a picture, offers it and lets an unused one be deleted', async () => {
    imagens.carregar(id);
    const fixture = await renderizar(ImagensDoTemplateComponent, { acao: 'Inserir' });
    const escolhidas: string[] = [];
    fixture.componentInstance.escolhida.subscribe((i) => escolhidas.push(i.imagemId));
    expect(textoDe(fixture)).toContain('Nenhuma imagem enviada.');
    escolher(fixture, png());
    await assentar(fixture);
    expect(escolhidas).toHaveLength(1);
    expect(textoDe(fixture)).toContain('800 × 400 px');
    expect(elemento<HTMLImageElement>(fixture, 'img').getAttribute('src')).toBe('blob:imagem');
    botao(fixture.nativeElement, 'Apagar').click();
    TestBed.inject(DialogoService).atual()!.responder(true);
    await assentar(fixture);
    expect(await firstValueFrom(TestBed.inject(DesenhoService).imagens(id))).toEqual([]);
  });

  it('shows why a file was refused', async () => {
    imagens.carregar(id);
    const fixture = await renderizar(ImagensDoTemplateComponent);
    escolher(fixture, new File(['GIF89a'], 'falso.png', { type: 'image/png' }));
    await assentar(fixture);
    expect(textoDe(fixture)).toContain('Envie uma imagem PNG ou JPEG.');
    escolher(fixture, new File(['x'], 'animacao.gif', { type: 'image/gif' }));
    await assentar(fixture);
    expect(textoDe(fixture)).toContain('animacao.gif: tipo não aceito.');
  });

  it('keeps the URLs until the editor is left', () => {
    const revogadas: string[] = [];
    URL.revokeObjectURL = (url) => revogadas.push(url);
    imagens.carregar(id);
    return new Promise<void>((pronto) => {
      imagens.enviar(png()).subscribe(async (imagem) => {
        await new Promise((r) => setTimeout(r));
        imagens.apagar(imagem.imagemId).subscribe(() => {
          expect(imagens.ausente(imagem.imagemId)).toBe(true);
          expect(imagens.urls()[imagem.imagemId]).toBe('blob:imagem');
          expect(revogadas).toEqual([]);
          TestBed.resetTestingModule();
          expect(revogadas).toEqual(['blob:imagem']);
          pronto();
        });
      });
    });
  });
});
