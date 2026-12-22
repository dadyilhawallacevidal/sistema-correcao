import { TestBed } from '@angular/core/testing';
import { MB, filtrarArquivos } from '@shared/utils/arquivo';
import { atualizar, botao, elemento, renderizar, textoDe } from '../../../../testing/apoio';
import { UploadArquivosComponent } from './upload-arquivos.component';

const arquivo = (nome: string, bytes = 10, type = 'application/pdf') =>
  new File([new Uint8Array(bytes)], nome, { type });

describe('file validation', () => {
  it('refuses wrong type, empty, too big, over count and over total', () => {
    const { arquivos, recusas } = filtrarArquivos(
      [arquivo('a.pdf', 50)],
      [
        arquivo('b.PDF', 40),
        arquivo('c.txt', 1, 'text/plain'),
        arquivo('d.pdf', 0),
        arquivo('e.pdf', 70),
        arquivo('f.pdf', 60),
        arquivo('g.pdf', 1),
      ],
      { aceitos: ['.pdf'], tamanhoMaximo: 60, tamanhoTotalMaximo: 140, quantidadeMaxima: 3 },
    );
    expect(arquivos.map((a) => a.name)).toEqual(['a.pdf', 'b.PDF', 'g.pdf']);
    expect(recusas.map((r) => r.split(':')[0])).toEqual(['c.txt', 'd.pdf', 'e.pdf', 'f.pdf']);
  });

  it('matches MIME types and wildcards', () => {
    const png = arquivo('m.bin', 1, 'image/png');
    expect(filtrarArquivos([], [png], { aceitos: ['image/*'] }).arquivos).toHaveLength(1);
    expect(filtrarArquivos([], [png], { aceitos: ['image/jpeg'] }).recusas).toHaveLength(1);
  });
});

describe('UploadArquivosComponent', () => {
  beforeEach(() => TestBed.configureTestingModule({}));

  it('accepts dropped files, lists refusals and lets one be removed', async () => {
    const fixture = await renderizar(UploadArquivosComponent, {
      aceitos: ['.pdf'],
      multiplo: true,
      tamanhoMaximo: MB,
    });
    const soltar = new Event('drop', { cancelable: true });
    Object.defineProperty(soltar, 'dataTransfer', {
      value: { files: [arquivo('a.pdf'), arquivo('x.txt'), arquivo('b.pdf')] },
    });
    elemento(fixture, 'label').dispatchEvent(soltar);
    await atualizar(fixture);

    expect(soltar.defaultPrevented).toBe(true);
    expect(fixture.componentInstance.arquivos().map((a) => a.name)).toEqual(['a.pdf', 'b.pdf']);
    expect(textoDe(fixture)).toContain('x.txt: tipo não aceito.');
    expect(textoDe(fixture)).toContain('até 1 MB por arquivo');

    botao(fixture.nativeElement, 'Remover').click();
    expect(fixture.componentInstance.arquivos().map((a) => a.name)).toEqual(['b.pdf']);
  });

  it('replaces the file when single and locks while sending', async () => {
    const fixture = await renderizar(UploadArquivosComponent);
    fixture.componentInstance.adicionar([arquivo('a.pdf')]);
    fixture.componentInstance.adicionar([arquivo('b.pdf'), arquivo('c.pdf')]);
    expect(fixture.componentInstance.arquivos().map((a) => a.name)).toEqual(['b.pdf']);

    fixture.componentRef.setInput('progresso', 40);
    await atualizar(fixture);
    fixture.componentInstance.adicionar([arquivo('d.pdf')]);
    expect(fixture.componentInstance.arquivos().map((a) => a.name)).toEqual(['b.pdf']);
    expect(elemento<HTMLInputElement>(fixture, 'input').disabled).toBe(true);
    expect(textoDe(fixture)).toContain('Enviando 40%');
  });
});
