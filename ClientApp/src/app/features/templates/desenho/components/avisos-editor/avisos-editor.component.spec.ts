import { TestBed } from '@angular/core/testing';
import { configurarComMock, renderizar, textoDe } from '../../../../../../testing/apoio';
import { LayoutDetalhe } from '../../../models/templates.model';
import { EditorDesenho } from '../../estado/editor-desenho';
import { AvisosEditorComponent } from './avisos-editor.component';

describe('AvisosEditorComponent', () => {
  beforeEach(() => {
    configurarComMock([EditorDesenho]);
    TestBed.inject(EditorDesenho);
  });

  it('summarizes what was recovered and lists the import warnings', async () => {
    const fixture = await renderizar(AvisosEditorComponent, {
      templateId: 'a',
      importacao: {
        recuperados: { textos: 2, imagens: 1, linhas: 3, retangulos: 0, ignorados: 4 },
        avisos: [{ codigo: 'ocr-indisponivel', mensagem: 'Os textos vieram como imagens.' }],
      },
    });
    expect(textoDe(fixture)).toContain('2 textos, 1 imagens, 3 linhas');
    expect(textoDe(fixture)).toContain('0 retângulos, 4 ignorados');
    expect(textoDe(fixture)).toContain('Os textos vieram como imagens.');
  });

  it('shows a master checked by its bubbles as information, not as a warning', async () => {
    const fixture = await renderizar(AvisosEditorComponent, {
      templateId: 'a',
      importacao: {
        recuperados: null,
        avisos: [
          { codigo: 'master-conferido', mensagem: 'O master atual foi conferido.' },
          { codigo: 'ocr-incompleto', mensagem: 'Texto veio como imagem.' },
        ],
      },
    });
    const alertas = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.alert')];
    expect(alertas.map((a) => a.className)).toEqual(['alert alert-info', 'alert alert-warning']);
    expect(alertas[0].textContent).toContain('O master atual foi conferido.');
  });

  it('says why a generated version cannot be published', async () => {
    const versaoGerada = {
      versao: 3,
      avisos: [{ codigo: 'bolha-nao-detectada', mensagem: 'Bolha não lida.', bloqueante: true }],
    } as unknown as LayoutDetalhe;
    const fixture = await renderizar(AvisosEditorComponent, { templateId: 'a', versaoGerada });
    expect(textoDe(fixture)).toContain('A versão 3 não pode ser publicada: Bolha não lida.');
    expect(textoDe(fixture)).not.toContain('Publicar na tela do template');
  });
});
