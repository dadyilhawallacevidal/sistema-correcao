import {
  Elemento,
  ElementoCodigoDeficiencia,
  ElementoGradeDeQuestoes,
} from '../../models/desenho.model';
import { PALETA } from '../utils/elementos';
import { caixaDoElemento, mmParaPontos } from '../utils/geometria';
import { EditorDesenho, documentoVazio } from './editor-desenho';
import { ElementoImagem } from '../../models/desenho.model';

const item = (chave: string) => PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;

function editorPronto(): EditorDesenho {
  const editor = new EditorDesenho();
  editor.cartao.set({ qtdQuestoes: 40, qtdAlternativas: 4 });
  editor.perfil.set({
    flags: ['ausente', 'deficiente', 'abandono', 'transferido'],
    letrasCodigo: '',
    porLinha: 5,
  });
  editor.carregar(documentoVazio());
  return editor;
}

const primeiro = (editor: EditorDesenho): Elemento => editor.documento().elementos[0];

describe('EditorDesenho', () => {
  it('inserts from the palette, selects and names the elements', () => {
    const editor = editorPronto();
    expect(editor.alterado()).toBe(false);
    editor.inserir(item('qr'));
    editor.inserir(item('grade'));
    editor.inserir(item('flags'));
    editor.inserir(item('nome'));
    editor.inserir(item('nome'));
    const [qr, grade, flags, nome, outroNome] = editor.documento().elementos;
    // Posição padrão (100 pt) já encaixada em 8 mm.
    expect(qr).toMatchObject({ id: 'qr', tipo: 'Qr', x: 94, y: 94, largura: 540 });
    // 40 questões em 2 colunas de 20, como no cenário US1.3.
    expect(grade).toMatchObject({
      colunas: 2,
      questoesPorColuna: 20,
      primeiraQuestao: 1,
      alternativas: 4,
      passoColuna: 561,
    });
    expect((grade as ElementoGradeDeQuestoes).quantidade).toBeUndefined();
    expect(flags).toMatchObject({
      itens: [
        { nome: 'ausente', rotulo: 'Ausente' },
        { nome: 'deficiente', rotulo: 'Deficiente' },
        { nome: 'abandono', rotulo: 'Abandono' },
        { nome: 'transferido', rotulo: 'Transferido' },
      ],
    });
    expect([nome.id, outroNome.id]).toEqual(['nome', 'nome-2']);
    expect(editor.selecionadoId()).toBe('nome-2');
    expect(editor.alterado()).toBe(true);
  });

  it('continues the numbering in a second grid', () => {
    const editor = editorPronto();
    editor.cartao.set({ qtdQuestoes: 50, qtdAlternativas: 5 });
    editor.inserir(item('grade'));
    editor.atualizar('grade', { colunas: 1, questoesPorColuna: 30 } as Partial<Elemento>);
    editor.inserir(item('grade'), { x: 1400, y: 1600 });
    expect(editor.documento().elementos[1]).toMatchObject({
      primeiraQuestao: 31,
      colunas: 1,
      questoesPorColuna: 20,
      alternativas: 5,
    });
  });

  it('snaps to the step in millimetres when dropping and moving', () => {
    const editor = editorPronto();
    editor.passoMm.set(5);
    editor.inserir(item('retangulo'), { x: 505, y: 1003 });
    expect([primeiro(editor).x, primeiro(editor).y]).toEqual([mmParaPontos(45), mmParaPontos(85)]);
    editor.mover('retangulo', 20, 0);
    expect(primeiro(editor).x).toBe(mmParaPontos(45));
    editor.mover('retangulo', 70, 0);
    expect(primeiro(editor).x).toBe(mmParaPontos(50));

    editor.encaixe.set(false);
    editor.mover('retangulo', 7, 3);
    expect([primeiro(editor).x, primeiro(editor).y]).toEqual([
      mmParaPontos(50) + 7,
      mmParaPontos(85) + 3,
    ]);
    expect(editor.passoDoTeclado()).toBe(1);
  });

  it('keeps the element inside the page', () => {
    const editor = editorPronto();
    editor.inserir(item('qr'));
    editor.mover('qr', -5000, 9000);
    expect([primeiro(editor).x, primeiro(editor).y]).toEqual([0, 3508 - 540]);
  });

  it('stays inside the right and bottom edges when the box has a fraction of a point', () => {
    const editor = editorPronto();
    // O rótulo de flag começa a 1,7 × raio: a borda direita do quadro não é inteira.
    editor.inserir(item('flags'), { x: 2400, y: 3450 });
    const caixa = () =>
      caixaDoElemento(primeiro(editor), editor.documento().bolha, editor.perfil());
    const dentro = () => {
      const { x, y, largura, altura } = caixa();
      expect(x + largura).toBeLessThanOrEqual(2480);
      expect(y + altura).toBeLessThanOrEqual(3508);
      expect(x + largura).toBeGreaterThan(2479);
      expect(y + altura).toBeGreaterThan(3507);
    };
    dentro();
    editor.mover('flags', -300, -300);
    editor.mover('flags', 900, 900);
    dentro();
  });

  it('resizes boxes, lines and grids with integer results and limits', () => {
    const editor = editorPronto();
    editor.encaixe.set(false);
    editor.inserir(item('qr'));
    expect(primeiro(editor)).toMatchObject({ x: 100, y: 100 });
    editor.redimensionar('qr', 'se', -1000, 100);
    expect(primeiro(editor)).toMatchObject({ largura: 300, altura: 640, x: 100, y: 100 });
    editor.redimensionar('qr', 'nw', -50, -40);
    expect(primeiro(editor)).toMatchObject({ largura: 350, altura: 680, x: 50, y: 60 });

    editor.inserir(item('linha'), { x: 200, y: 2000 });
    editor.redimensionar('linha', 'e', 100, 0);
    expect(editor.documento().elementos[1]).toMatchObject({ comprimento: 1300, x: 200 });
    editor.redimensionar('linha', 'w', 100, 0);
    expect(editor.documento().elementos[1]).toMatchObject({ comprimento: 1200, x: 300 });

    editor.inserir(item('grade'));
    editor.redimensionar('grade', 'se', 81.3, 190.4);
    const grade = editor.documento().elementos[2] as ElementoGradeDeQuestoes;
    expect([grade.passoAlternativa, grade.passoColuna, grade.passoQuestao]).toEqual([92, 617, 95]);
    editor.redimensionar('grade', 'se', -5000, -5000);
    expect((editor.documento().elementos[2] as ElementoGradeDeQuestoes).passoQuestao).toBe(53);
  });

  it('spreads the drag of the code handle over the gaps of the profile', () => {
    const editor = editorPronto();
    editor.encaixe.set(false);
    const passos = (letrasCodigo: string, porLinha: number) => {
      editor.perfil.set({ flags: [], letrasCodigo, porLinha });
      editor.carregar(documentoVazio());
      editor.inserir(item('codigo'), { x: 500, y: 500 });
      editor.redimensionar('codigo', 'se', 60, 60);
      const c = primeiro(editor) as ElementoCodigoDeficiencia;
      return [c.passoX, c.passoY];
    };
    // 3 por linha em 3 linhas: 2 vãos em cada direção.
    expect(passos('ABCDEFGHI', 3)).toEqual([84 + 30, 85 + 30]);
    // Uma linha só: não há passo vertical para mudar.
    expect(passos('ABCDE', 5)).toEqual([84 + 15, 85]);
  });

  it('does not let a handle take the element out of the page', () => {
    const editor = editorPronto();
    const caixa = (i: number) =>
      caixaDoElemento(editor.documento().elementos[i], editor.documento().bolha, editor.perfil());
    for (const encaixe of [false, true]) {
      editor.carregar(documentoVazio());
      editor.encaixe.set(encaixe);
      editor.inserir(item('retangulo'), { x: 100, y: 100 });
      editor.redimensionarNoGesto('retangulo', 'se', 9000, 9000);
      editor.concluirGesto();
      const { x, y } = primeiro(editor);
      expect(caixa(0)).toEqual({ x, y, largura: 2480 - x, altura: 3508 - y });
      editor.redimensionarNoGesto('retangulo', 'nw', -9000, -9000);
      editor.concluirGesto();
      expect(caixa(0)).toEqual({ x: 0, y: 0, largura: 2480, altura: 3508 });

      editor.inserir(item('linha'), { x: 200, y: 2000 });
      editor.redimensionar('linha', 'e', 9000, 0);
      expect(caixa(1).x + caixa(1).largura).toBe(2480);
      editor.redimensionar('linha', 'w', -9000, 0);
      expect(caixa(1)).toMatchObject({ x: 0, largura: 2480 });

      editor.inserir(item('grade'), { x: 1200, y: 1600 });
      editor.inserir(item('flags'), { x: 200, y: 2600 });
      for (const [i, id] of [
        [2, 'grade'],
        [3, 'flags'],
      ] as const) {
        editor.redimensionarNoGesto(id, 'se', 9000, 9000);
        editor.concluirGesto();
        const { x, y, largura, altura } = caixa(i);
        expect(x + largura, id).toBeLessThanOrEqual(2480);
        expect(y + altura, id).toBeLessThanOrEqual(3508);
        expect(x + largura, id).toBeGreaterThan(2460);
        expect(y + altura, id).toBeGreaterThan(3460);
      }
    }
  });

  it('counts a whole handle gesture as one history step', () => {
    const editor = editorPronto();
    editor.encaixe.set(false);
    editor.inserir(item('retangulo'), { x: 100, y: 100 });
    for (const dx of [10, 20, 30]) editor.redimensionarNoGesto('retangulo', 'e', dx, 0);
    editor.concluirGesto();
    expect(primeiro(editor)).toMatchObject({ largura: 630 });
    editor.desfazer();
    expect(primeiro(editor)).toMatchObject({ largura: 600 });
    editor.redimensionarNoGesto('retangulo', 'e', 0, 0);
    editor.concluirGesto();
    expect(editor.podeRefazer()).toBe(true);
  });

  it('duplicates and deletes the selected element', () => {
    const editor = editorPronto();
    editor.inserir(item('texto'), { x: 100, y: 100 });
    editor.duplicar('texto');
    expect(editor.documento().elementos.map((e) => e.id)).toEqual(['texto', 'texto-2']);
    expect(editor.selecionadoId()).toBe('texto-2');
    expect(editor.documento().elementos[1].x).toBe(primeiro(editor).x + mmParaPontos(5));
    editor.excluir('texto-2');
    expect(editor.documento().elementos).toHaveLength(1);
    expect(editor.selecionadoId()).toBeNull();
  });

  it('undoes and redoes at least 50 steps exactly', () => {
    const editor = editorPronto();
    editor.encaixe.set(false);
    editor.inserir(item('retangulo'), { x: 100, y: 100 });
    const estados = [editor.documento()];
    for (let i = 0; i < 60; i++) {
      editor.mover('retangulo', 1, 0);
      estados.push(editor.documento());
    }
    for (let i = 59; i >= 0; i--) {
      editor.desfazer();
      expect(editor.documento()).toBe(estados[i]);
    }
    for (let i = 1; i <= 60; i++) {
      editor.refazer();
      expect(editor.documento()).toBe(estados[i]);
    }
    editor.desfazer();
    editor.mover('retangulo', 5, 5);
    expect(editor.podeRefazer()).toBe(false);
  });

  it('tracks unsaved changes and keeps the zoom between 25 and 200', () => {
    const editor = editorPronto();
    editor.inserir(item('qr'));
    const enviado = editor.documento();
    editor.marcarSalvo(enviado);
    expect(editor.alterado()).toBe(false);
    editor.mover('qr', 200, 0);
    expect(editor.alterado()).toBe(true);
    editor.desfazer();
    expect(editor.alterado()).toBe(false);
    editor.definirZoom(10);
    expect(editor.zoom()).toBe(25);
    editor.definirZoom(500);
    expect(editor.zoom()).toBe(200);
    // O zoom não muda as coordenadas gravadas.
    expect(editor.documento()).toBe(enviado);
  });

  it('changes nothing in read-only mode', () => {
    const editor = editorPronto();
    editor.inserir(item('qr'));
    editor.somenteLeitura.set(true);
    const documento = editor.documento();
    editor.inserir(item('grade'));
    editor.mover('qr', 100, 100);
    editor.redimensionar('qr', 'se', 100, 100);
    editor.redimensionarNoGesto('qr', 'se', 100, 100);
    editor.duplicar('qr');
    editor.excluir('qr');
    editor.atualizarBolha({ raio: 30 });
    editor.desfazer();
    expect(editor.documento()).toBe(documento);
    expect(editor.podeDesfazer()).toBe(false);
  });
});

describe('EditorDesenho: images and page', () => {
  const caixa = (editor: EditorDesenho) => {
    const e = editor.documento().elementos[0] as ElementoImagem;
    return { x: e.x, y: e.y, largura: e.largura, altura: e.altura };
  };
  const novo = (manterProporcao: boolean) => {
    const editor = new EditorDesenho();
    editor.encaixe.set(false);
    editor.carregar({
      ...documentoVazio(),
      elementos: [
        {
          id: 'img',
          tipo: 'Imagem',
          x: 100,
          y: 100,
          largura: 400,
          altura: 200,
          imagemId: 'a',
          opacidade: 1,
          manterProporcao,
        },
      ],
    });
    return editor;
  };

  it('keeps the proportion while resizing, anchored on the opposite edge', () => {
    const editor = novo(true);
    editor.redimensionar('img', 'e', 200, 0);
    expect(caixa(editor)).toEqual({ x: 100, y: 100, largura: 600, altura: 300 });
    editor.redimensionar('img', 'nw', 200, 0);
    expect(caixa(editor)).toEqual({ x: 300, y: 200, largura: 400, altura: 200 });
    editor.redimensionar('img', 'se', 9000, 0);
    expect(caixa(editor)).toEqual({ x: 300, y: 200, largura: 2180, altura: 1090 });
  });

  it('stretches freely without it', () => {
    const editor = novo(false);
    editor.redimensionar('img', 'e', 200, 0);
    expect(caixa(editor)).toEqual({ x: 100, y: 100, largura: 600, altura: 200 });
  });

  it('undoes and redoes the background and the watermark', () => {
    const editor = novo(true);
    editor.definirFundo({ tipo: 'cor', cor: '#eeeeee' });
    editor.definirMarcaDagua({ imagemId: 'a', opacidade: 0.15, escala: 50, rotacao: 0 });
    editor.definirFundo({ tipo: 'cor', cor: '#eeeeee' });
    editor.desfazer();
    expect(editor.documento().pagina.marcaDagua).toBeUndefined();
    expect(editor.documento().pagina.fundo?.cor).toBe('#eeeeee');
    editor.desfazer();
    expect(editor.documento().pagina.fundo).toBeUndefined();
    expect(editor.alterado()).toBe(false);
    editor.refazer();
    editor.refazer();
    expect(editor.documento().pagina.marcaDagua?.imagemId).toBe('a');
    editor.definirFundo({ tipo: 'nenhum' });
    editor.definirMarcaDagua(null);
    expect(editor.documento().pagina).toEqual({ largura: 2480, altura: 3508 });
  });
});

describe('EditorDesenho: the same content is no change', () => {
  it('records nothing when only the key order differs', () => {
    const editor = new EditorDesenho();
    editor.carregar(documentoVazio());
    editor.definirMarcaDagua({ imagemId: 'a', opacidade: 0.15, escala: 50, rotacao: 0 });
    editor.definirFundo({ tipo: 'imagem', imagemId: 'a', opacidade: 0.3 });
    editor.marcarSalvo(editor.documento());
    editor.definirFundo({ tipo: 'cor', cor: '#eeeeee' });
    editor.desfazer();
    editor.definirMarcaDagua({ rotacao: 0, escala: 50, opacidade: 0.15, imagemId: 'a' });
    editor.definirFundo({ opacidade: 0.3, imagemId: 'a', tipo: 'imagem' });
    expect(editor.alterado()).toBe(false);
    expect(editor.podeRefazer()).toBe(true);
  });
});
