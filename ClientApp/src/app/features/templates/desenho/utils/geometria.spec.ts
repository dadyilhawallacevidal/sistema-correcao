import { DocumentoDesenho } from '../../models/desenho.model';
import {
  Bolha,
  ElementoGradeDeQuestoes,
  ElementoQuadroDeFlags,
  PerfilDoDesenho,
} from '../../models/desenho.model';
import {
  arredondar,
  bolhasDoElemento,
  caixaDoElemento,
  caixasDeTinta,
  LARGURA_DO_CARACTERE,
  encaixar,
  letrasDoCabecalho,
  linhasDoTexto,
  mmParaPontos,
  numerosDaGrade,
  pontosParaMm,
  ptParaPontos,
  quebrarTexto,
  larguraMedida,
  rotulosDeFlags,
  totalDeQuestoes,
  limpeza,
  caixaDaMarca,
} from './geometria';
import familias from '../../../../../assets/familias-de-fonte.json';
import { ESTILO_PADRAO, FAMILIAS } from './elementos';

const bolha: Bolha = { raio: 23, espessura: 3 };
const perfil: PerfilDoDesenho = {
  flags: ['ausente', 'deficiente'],
  letrasCodigo: 'ABCDEFGHIJ',
  porLinha: 5,
};

const grade: ElementoGradeDeQuestoes = {
  id: 'g1',
  tipo: 'GradeDeQuestoes',
  x: 306,
  y: 2074,
  colunas: 2,
  questoesPorColuna: 20,
  primeiraQuestao: 1,
  alternativas: 4,
  passoAlternativa: 84,
  passoQuestao: 85,
  passoColuna: 561,
  numeracao: true,
  letraNaBolha: false,
  cabecalhoDeLetras: true,
};

const quadro: ElementoQuadroDeFlags = {
  id: 'f1',
  tipo: 'QuadroDeFlags',
  x: 192,
  y: 1110,
  passoY: 85,
  larguraRotulo: 500,
  itens: [
    { nome: 'ausente', rotulo: 'Ausente' },
    { nome: 'deficiente', rotulo: '' },
  ],
};

describe('geometria', () => {
  it('rounds half away from zero and converts mm and points', () => {
    expect([arredondar(2.5), arredondar(-2.5), arredondar(2.4)]).toEqual([3, -3, 2]);
    // 1 mm = 2480 / 210 ≈ 11,81 pontos.
    expect([mmParaPontos(1), mmParaPontos(210), mmParaPontos(-10)]).toEqual([12, 2480, -118]);
    expect(pontosParaMm(2480)).toBe(210);
    expect(pontosParaMm(mmParaPontos(25))).toBe(24.98);
    expect(ptParaPontos(72)).toBe(300);
  });

  it('snaps in millimetres before converting', () => {
    expect(encaixar(100, 1)).toBe(mmParaPontos(8));
    expect(encaixar(100, 5)).toBe(mmParaPontos(10));
    expect(encaixar(-100, 5)).toBe(mmParaPontos(-10));
  });

  it('places the bubbles of a grid as the contract says', () => {
    const bolhas = bolhasDoElemento(grade, perfil);
    expect(bolhas).toHaveLength(160);
    // coluna 1, linha 2, alternativa 3 → questão 23, letra D.
    const b = bolhas.find((x) => x.questao === 23 && x.letra === 'D')!;
    expect([b.x, b.y]).toEqual([306 + 561 + 3 * 84, 2074 + 2 * 85]);
  });

  it('leaves only the last column incomplete', () => {
    const incompleta = { ...grade, quantidade: 31 };
    expect(totalDeQuestoes(incompleta)).toBe(31);
    const numeros = numerosDaGrade(incompleta, bolha.raio);
    expect(numeros).toHaveLength(31);
    expect(numeros.at(-1)!.caixa.y).toBeCloseTo(2074 + 10 * 85 - 0.6 * 23);
  });

  it('places flags and code bubbles, using the profile for the code', () => {
    expect(bolhasDoElemento(quadro, perfil).map((b) => [b.x, b.y])).toEqual([
      [192, 1110],
      [192, 1195],
    ]);
    const codigo = bolhasDoElemento(
      { id: 'c', tipo: 'CodigoDeficiencia', x: 100, y: 200, passoX: 80, passoY: 90, rotulos: true },
      perfil,
    );
    expect(codigo).toHaveLength(10);
    expect([codigo[7].x, codigo[7].y, codigo[7].letra]).toEqual([260, 290, 'H']);
  });

  it('computes the fixed ink boxes of the grid and of the flags', () => {
    const [primeiro] = numerosDaGrade(grade, 23);
    expect(primeiro.caixa).toEqual({
      x: 306 - 1.7 * 23 - 3.2 * 23,
      y: 2074 - 0.6 * 23,
      largura: 3.2 * 23,
      altura: 1.2 * 23,
    });
    const [letraA] = letrasDoCabecalho(grade, 23);
    expect(letraA.caixa.x).toBeCloseTo(306 - 0.8 * 23);
    expect(letraA.caixa.y + letraA.caixa.altura).toBeCloseTo(2074 - 1.7 * 23);
    const rotulos = rotulosDeFlags(quadro, 23);
    expect(rotulos).toHaveLength(1);
    expect(rotulos[0].caixa).toEqual({
      x: 192 + 1.7 * 23,
      y: 1110 - 0.7 * 23,
      largura: 500,
      altura: 1.4 * 23,
    });
  });

  it('counts the border of a rectangle, not its empty inside', () => {
    const retangulo = {
      id: 'r',
      tipo: 'Retangulo' as const,
      x: 0,
      y: 0,
      largura: 100,
      altura: 50,
      espessura: 4,
      preenchimento: 'nenhum' as const,
    };
    expect(caixasDeTinta(retangulo, bolha)).toHaveLength(4);
    expect(caixasDeTinta({ ...retangulo, preenchimento: 'cinza' }, bolha)).toEqual([
      expect.objectContaining({ tipo: 'preenchimento', largura: 100, altura: 50 }),
    ]);
    expect(caixasDeTinta({ ...retangulo, espessura: 0 }, bolha)).toHaveLength(0);
  });

  it('splits a 2000 character word quickly and without losing characters', () => {
    const palavra = 'W'.repeat(2000);
    const inicio = performance.now();

    const linhas = quebrarTexto(palavra, 2000, 50, false);

    expect(performance.now() - inicio).toBeLessThan(200);
    expect(linhas.join('')).toBe(palavra);
    expect(linhas.length).toBeGreaterThan(1);
    expect(larguraMedida(linhas[0], 50, false)).toBeLessThanOrEqual(2000);
    expect(larguraMedida(linhas[0] + 'W', 50, false)).toBeGreaterThan(2000);
  });

  it('wraps words and cuts the lines that do not fit the box', () => {
    expect(quebrarTexto('um dois três', 80, 20, false)).toEqual(['um', 'dois', 'três']);
    const texto = {
      id: 't',
      tipo: 'Texto' as const,
      x: 0,
      y: 0,
      largura: 600,
      altura: 148,
      texto: 'Preencha toda a bolha com caneta preta. Não rasure o cartão.',
      tamanhoFonte: 12,
      negrito: false,
      alinhamento: 'centro' as const,
    };
    const { linhas, cortado } = linhasDoTexto(texto);
    expect(linhas).toHaveLength(1);
    expect(cortado).toBe(true);
    expect(linhas[0].x).toBe(300);
    expect(linhas[0].y).toBe(24);
  });

  it('bounds a grid by its bubbles and numbers', () => {
    const c = caixaDoElemento({ ...grade, cabecalhoDeLetras: false }, bolha, perfil);
    expect(c.x).toBeCloseTo(306 - 4.9 * 23);
    expect(c.x + c.largura).toBe(306 + 561 + 3 * 84 + 23);
    expect(c.y + c.altura).toBe(2074 + 19 * 85 + 23);
  });
});

describe('text style', () => {
  const texto = (extra: Record<string, unknown> = {}) => ({
    ...{ id: 't', tipo: 'Texto' as const, x: 100, y: 100, largura: 800, altura: 300 },
    ...{ texto: 'Cartão de respostas', tamanhoFonte: 12, alinhamento: 'esquerda' as const },
    ...ESTILO_PADRAO,
    ...extra,
  });

  it('offers exactly the closed list of families shared with the server', () => {
    expect(FAMILIAS).toEqual(familias);
    expect(Object.keys(LARGURA_DO_CARACTERE)).toEqual(familias);
    expect(FAMILIAS).toHaveLength(6);
  });

  it('estimates the width by family and weight', () => {
    const larguraDe = (extra: Record<string, unknown>) =>
      linhasDoTexto(texto(extra)).linhas[0].caixa.largura;
    expect(larguraDe({ familia: 'Liberation Serif' })).toBeLessThan(larguraDe({}));
    expect(larguraDe({ negrito: true })).toBeGreaterThan(larguraDe({}));
  });

  it('counts the underline as ink and ignores almost white text', () => {
    const altura = (extra: Record<string, unknown>) =>
      caixasDeTinta(texto(extra), bolha)[0].altura;
    expect(altura({ sublinhado: true })).toBeGreaterThan(altura({}));
    expect(caixasDeTinta(texto({ cor: '#fafafa' }), bolha)).toEqual([]);
    const caixa = { ...texto({ cor: '#ffffff' }), tipo: 'CaixaDeTexto' as const, espessura: 3 };
    expect(caixasDeTinta(caixa, bolha).map((t) => t.tipo)).toEqual(Array(4).fill('borda'));
  });
});

describe('image and page layer', () => {
  const perfil = { flags: [], letrasCodigo: '', porLinha: 5 };
  const imagem = {
    id: 'img',
    tipo: 'Imagem' as const,
    x: 10,
    y: 20,
    largura: 400,
    altura: 200,
    imagemId: 'a',
    opacidade: 1,
    manterProporcao: true,
  };
  const bolha = { raio: 23, espessura: 3 };

  it('treats the image as ink and a box, never as bubbles', () => {
    expect(bolhasDoElemento(imagem, perfil)).toEqual([]);
    expect(caixasDeTinta(imagem, bolha).map((t) => t.tipo)).toEqual(['imagem']);
    expect(caixaDoElemento(imagem, bolha, perfil)).toEqual({
      x: 10,
      y: 20,
      largura: 400,
      altura: 200,
    });
  });

  it('cleans under bubbles and the QR only with a background or a watermark', () => {
    const documento: DocumentoDesenho = {
      versaoEsquema: 2,
      pagina: { largura: 2480, altura: 3508 },
      bolha,
      elementos: [
        {
          id: 'f',
          tipo: 'QuadroDeFlags' as const,
          x: 200,
          y: 900,
          passoY: 70,
          larguraRotulo: 300,
          itens: [{ nome: 'faltou', rotulo: 'Faltou' }],
        },
        { id: 'qr', tipo: 'Qr' as const, x: 100, y: 100, largura: 250, altura: 250 },
      ],
    };
    expect(limpeza(documento, perfil)).toEqual({ discos: [], regioes: [] });
    const comCor = {
      ...documento,
      pagina: { ...documento.pagina, fundo: { tipo: 'cor' as const, cor: '#eeeeee' } },
    };
    expect(limpeza(comCor, perfil)).toEqual({
      discos: [{ x: 200, y: 900, raio: 1.6 * 23 + 8 }],
      regioes: [{ x: 100, y: 100, largura: 250, altura: 250 }],
    });
  });

  it('sizes the watermark by the page width, centred by default', () => {
    const marca = { imagemId: 'a', opacidade: 0.15, escala: 50, rotacao: 0 };
    expect(caixaDaMarca(marca, { largura: 2480, altura: 3508 }, { largura: 200, altura: 100 })).toEqual(
      { x: 620, y: 1444, largura: 1240, altura: 620 },
    );
  });
});
