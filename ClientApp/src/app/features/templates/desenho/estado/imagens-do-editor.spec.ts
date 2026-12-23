import { TestBed } from '@angular/core/testing';
import { Subject, firstValueFrom } from 'rxjs';
import { GESTOR, configurarComMock, entrar } from '../../../../../testing/apoio';
import { IDS_PILOTO } from '../../../../mock/piloto/base';
import { DesenhoService } from '../services/desenho.service';
import { EditorDesenho, documentoVazio } from './editor-desenho';
import { ImagensDoEditor } from './imagens-do-editor';

const id = IDS_PILOTO.templateDesenhado;

const png = () => {
  const b = new Uint8Array(32);
  b.set([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]);
  new DataView(b.buffer).setUint32(16, 800);
  new DataView(b.buffer).setUint32(20, 400);
  return new File([b], 'logo.png', { type: 'image/png' });
};

describe('ImagensDoEditor', () => {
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

  const lida = () => vi.waitFor(() => expect(imagens.lista()).not.toBeNull());

  it('keeps sending and deleting pictures out of the history', async () => {
    imagens.carregar(id);
    await lida();
    const imagem = await firstValueFrom(imagens.enviar(png()));
    await firstValueFrom(imagens.apagar(imagem.imagemId));
    expect(editor.podeDesfazer()).toBe(false);
    expect(editor.alterado()).toBe(false);
  });

  it('calls nothing missing while the list is being read again', async () => {
    imagens.carregar(id);
    await lida();
    // O mock responde na hora: a releitura fica pendurada até aqui.
    const resposta = new Subject<never[]>();
    vi.spyOn(TestBed.inject(DesenhoService), 'imagens').mockReturnValue(resposta);
    imagens.carregar(id);
    expect(imagens.lista()).toBeNull();
    expect(imagens.ausente('nova')).toBe(false);
    resposta.next([]);
    expect(imagens.ausente('nova')).toBe(true);
  });
});
