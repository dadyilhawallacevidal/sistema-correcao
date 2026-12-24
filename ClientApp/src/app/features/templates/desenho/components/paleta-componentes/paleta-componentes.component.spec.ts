import { CdkDrag } from '@angular/cdk/drag-drop';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { atualizar, elemento, renderizar } from '../../../../../../testing/apoio';
import { EditorDesenho } from '../../estado/editor-desenho';
import { PaletaComponentesComponent, SolturaDaPaleta } from './paleta-componentes.component';

describe('PaletaComponentesComponent', () => {
  let editor: EditorDesenho;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [EditorDesenho] });
    editor = TestBed.inject(EditorDesenho);
    editor.cartao.set({ qtdQuestoes: 40, qtdAlternativas: 4 });
    editor.perfil.set({ flags: ['ausente'], letrasCodigo: '', porLinha: 5 });
  });

  const botao = (raiz: HTMLElement, chave: string) =>
    raiz.querySelector<HTMLButtonElement>(`button[data-item=${chave}]`)!;

  it('offers every component of FR-006 and inserts on click', async () => {
    const fixture = await renderizar(PaletaComponentesComponent);
    const raiz = fixture.nativeElement as HTMLElement;
    expect([...raiz.querySelectorAll('button')].map((b) => b.textContent!.trim())).toEqual([
      'QR Code', 'Nome do aluno', 'Matrícula', 'Turma', 'Unidade',
      'Grade de questões', 'Quadro de flags', 'Código de deficiência',
      'Retângulo', 'Caixa de texto', 'Linha', 'Texto', 'Logo do cliente', 'Logo da empresa',
      'Imagem…',
    ]);
    elemento<HTMLButtonElement>(fixture, 'button[data-item=qr]').click();
    botao(raiz, 'grade').click();
    expect(editor.documento().elementos.map((e) => e.tipo)).toEqual(['Qr', 'GradeDeQuestoes']);
  });

  it('blocks what the template does not have', async () => {
    const fixture = await renderizar(PaletaComponentesComponent);
    const raiz = fixture.nativeElement as HTMLElement;
    expect(botao(raiz, 'codigo').disabled).toBe(true);
    expect(botao(raiz, 'codigo').title).toContain('não tem letras');
    expect(botao(raiz, 'flags').disabled).toBe(false);
    editor.somenteLeitura.set(true);
    await atualizar(fixture);
    expect([...raiz.querySelectorAll('button')].every((b) => b.disabled)).toBe(true);
  });

  it('drags with a preview outside the palette, which keeps its scroll', async () => {
    const fixture = await renderizar(PaletaComponentesComponent);
    const arrastaveis = fixture.debugElement.queryAll(By.directive(CdkDrag));
    expect(arrastaveis).toHaveLength(14);
    for (const arrastavel of arrastaveis) {
      const arraste = arrastavel.injector.get(CdkDrag);
      expect(arraste.dropContainer?.sortingDisabled).toBe(true);
      expect(arraste.previewContainer).toBe('global');
    }
  });

  it('emits the drop point of a drag and ignores the click that ends it', async () => {
    const fixture = await renderizar(PaletaComponentesComponent);
    const componente = fixture.componentInstance;
    const solturas: SolturaDaPaleta[] = [];
    componente.soltar.subscribe((s) => solturas.push(s));
    componente['iniciarArraste']();
    componente.aoSoltar(
      { chave: 'linha', tipo: 'Linha', rotulo: 'Linha' },
      { dropPoint: { x: 10, y: 20 }, source: { reset: () => undefined } },
    );
    botao(fixture.nativeElement, 'linha').click();
    expect(solturas).toEqual([expect.objectContaining({ clientX: 10, clientY: 20 })]);
    expect(editor.documento().elementos).toHaveLength(0);
  });
});
