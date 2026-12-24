/*
 * Geometria do desenho: mm ↔ pontos, posição das bolhas e caixas de tinta, como em
 * specs/001-editor-layout-master/contracts/desenho-v1.md. O servidor é quem vale; o editor
 * repete as mesmas contas para desenhar na tela.
 */
import { signal } from '@angular/core';
import {
  Bolha,
  Elemento,
  ElementoCaixaDeTexto,
  ElementoCodigoDeficiencia,
  ElementoGradeDeQuestoes,
  ElementoLinha,
  ElementoQuadroDeFlags,
  ElementoTexto,
  FamiliaDeFonte,
  PerfilDoDesenho,
  DocumentoDesenho,
  MarcaDagua,
  Pagina,
} from '../../models/desenho.model';

export const LARGURA_PAGINA = 2480;
export const ALTURA_PAGINA = 3508;
export const LARGURA_PAGINA_MM = 210;
export const PONTOS_POR_MM = LARGURA_PAGINA / LARGURA_PAGINA_MM;
/** Margem interna de `Texto` e `CaixaDeTexto`: 2 mm. */
export const MARGEM_DO_TEXTO = 24;
export const ENTRELINHA = 1.2;
export const LETRAS = 'ABCDEFGHIJ';

/** Regra única de arredondamento do contrato: meio para longe do zero. */
export function arredondar(valor: number): number {
  return Math.sign(valor) * Math.round(Math.abs(valor)) || 0;
}

export const mmParaPontos = (mm: number): number =>
  arredondar((mm * LARGURA_PAGINA) / LARGURA_PAGINA_MM);

export const pontosParaMm = (pontos: number, casas = 2): number => {
  const fator = 10 ** casas;
  return arredondar((pontos / PONTOS_POR_MM) * fator) / fator;
};

/** Pixels de um texto de `pt` pontos na página de 300 dpi. */
export const ptParaPontos = (pt: number): number => (pt * 300) / 72;

/** O encaixe é calculado em mm e o resultado convertido pela regra única. */
export function encaixar(pontos: number, passoMm: number): number {
  return mmParaPontos(arredondar(pontos / PONTOS_POR_MM / passoMm) * passoMm);
}

/** Luminância relativa (WCAG) de `#rrggbb`, 0..1. */
export function luminancia(cor: string): number {
  const [r, v, a] = [1, 3, 5].map((i) => {
    const c = parseInt(cor.slice(i, i + 2), 16) / 255;
    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r + 0.7152 * v + 0.0722 * a;
}

/** Texto quase branco não é tinta nem estrutura de alinhamento. */
export const textoClaro = (cor: string | undefined): boolean => !!cor && luminancia(cor) > 0.85;

export interface Caixa {
  x: number;
  y: number;
  largura: number;
  altura: number;
}

export interface BolhaPosicionada {
  x: number;
  y: number;
  elementoId: string;
  tipo: 'questao' | 'flag' | 'codigo';
  /** Número da questão (só `questao`). */
  questao?: number;
  /** Alternativa (`questao`), item do quadro (`flag`) ou posição no código, base 0. */
  indice: number;
  letra: string;
}

export const totalDeQuestoes = (g: ElementoGradeDeQuestoes): number =>
  Math.min(g.quantidade ?? g.colunas * g.questoesPorColuna, g.colunas * g.questoesPorColuna);

/** Número, coluna e linha de cada questão da grade. */
export function questoesDaGrade(g: ElementoGradeDeQuestoes) {
  return Array.from({ length: totalDeQuestoes(g) }, (_, k) => {
    const coluna = Math.floor(k / g.questoesPorColuna);
    const linha = k % g.questoesPorColuna;
    return { numero: g.primeiraQuestao + k, coluna, linha };
  });
}

export function bolhasDoElemento(e: Elemento, perfil: PerfilDoDesenho): BolhaPosicionada[] {
  switch (e.tipo) {
    case 'GradeDeQuestoes':
      return questoesDaGrade(e).flatMap(({ numero, coluna, linha }) =>
        Array.from({ length: e.alternativas }, (_, a) => ({
          x: e.x + coluna * e.passoColuna + a * e.passoAlternativa,
          y: e.y + linha * e.passoQuestao,
          elementoId: e.id,
          tipo: 'questao' as const,
          questao: numero,
          indice: a,
          letra: LETRAS[a] ?? '',
        })),
      );
    case 'QuadroDeFlags':
      return e.itens.map((_, i) => ({
        x: e.x,
        y: e.y + i * e.passoY,
        elementoId: e.id,
        tipo: 'flag' as const,
        indice: i,
        letra: '',
      }));
    case 'CodigoDeficiencia': {
      const porLinha = Math.max(1, perfil.porLinha);
      return [...perfil.letrasCodigo].map((letra, i) => ({
        x: e.x + (i % porLinha) * e.passoX,
        y: e.y + Math.floor(i / porLinha) * e.passoY,
        elementoId: e.id,
        tipo: 'codigo' as const,
        indice: i,
        letra,
      }));
    }
    case 'Imagem':
      return [];
    default:
      return [];
  }
}

export interface RotuloImpresso {
  texto: string;
  caixa: Caixa;
  ancora: 'start' | 'middle' | 'end';
}

/** Número da questão: 3,2R × 1,2R, borda direita em `cx − 1,7R`. */
export function numerosDaGrade(g: ElementoGradeDeQuestoes, raio: number): RotuloImpresso[] {
  if (!g.numeracao) return [];
  return questoesDaGrade(g).map(({ numero, coluna, linha }) => {
    const cx = g.x + coluna * g.passoColuna;
    const cy = g.y + linha * g.passoQuestao;
    return {
      texto: String(numero),
      ancora: 'end',
      caixa: {
        x: cx - 1.7 * raio - 3.2 * raio,
        y: cy - 0.6 * raio,
        largura: 3.2 * raio,
        altura: 1.2 * raio,
      },
    };
  });
}

/** Cinza do fundo da numeração. */
export const CINZA_DA_NUMERACAO = '#c8c8c8';
/** O fundo da numeração termina a 1,2 raio do centro da primeira bolha. */
export const DISTANCIA_DO_FUNDO = 1.2;

/** Um retângulo por coluna, da borda esquerda dos números, com meio passo acima e abaixo. */
export function fundosDaNumeracao(g: ElementoGradeDeQuestoes, raio: number): Caixa[] {
  if (g.fundoNumeracao !== 'cinza') return [];
  const total = totalDeQuestoes(g);
  const porColuna = Math.max(1, g.questoesPorColuna);
  return Array.from({ length: Math.ceil(total / porColuna) }, (_, c) => {
    const cx = g.x + c * g.passoColuna;
    const linhas = Math.min(porColuna, total - c * porColuna);
    const x = cx - 1.7 * raio - 3.2 * raio;
    return {
      x,
      y: g.y - 0.5 * g.passoQuestao,
      largura: cx - DISTANCIA_DO_FUNDO * raio - x,
      altura: linhas * g.passoQuestao,
    };
  });
}

/** Letras acima da primeira linha de cada coluna: 1,6R × 1,2R, borda inferior em `cy − 1,7R`. */
export function letrasDoCabecalho(g: ElementoGradeDeQuestoes, raio: number): RotuloImpresso[] {
  if (!g.cabecalhoDeLetras) return [];
  const colunas = Math.ceil(totalDeQuestoes(g) / Math.max(1, g.questoesPorColuna));
  return Array.from({ length: colunas }, (_, c) =>
    Array.from({ length: g.alternativas }, (_, a): RotuloImpresso => {
      const cx = g.x + c * g.passoColuna + a * g.passoAlternativa;
      return {
        texto: LETRAS[a] ?? '',
        ancora: 'middle',
        caixa: {
          x: cx - 0.8 * raio,
          y: g.y - 1.7 * raio - 1.2 * raio,
          largura: 1.6 * raio,
          altura: 1.2 * raio,
        },
      };
    }),
  ).flat();
}

/** Rótulo de flag: `larguraRotulo` × 1,4R, a partir de `cx + 1,7R`. Vazio não gera tinta. */
export function rotulosDeFlags(q: ElementoQuadroDeFlags, raio: number): RotuloImpresso[] {
  return q.itens.flatMap((item, i): RotuloImpresso[] =>
    item.rotulo.trim()
      ? [
          {
            texto: item.rotulo,
            ancora: 'start',
            caixa: {
              x: q.x + 1.7 * raio,
              y: q.y + i * q.passoY - 0.7 * raio,
              largura: q.larguraRotulo,
              altura: 1.4 * raio,
            },
          },
        ]
      : [],
  );
}

export function caixaDaLinha(l: ElementoLinha): Caixa {
  return l.orientacao === 'horizontal'
    ? { x: l.x, y: l.y, largura: l.comprimento, altura: l.espessura }
    : { x: l.x, y: l.y, largura: l.espessura, altura: l.comprimento };
}

/**
 * Largura média de um caractere por família (normal, negrito), em múltiplos do corpo, para quando
 * não há como medir a fonte. Só para a tela: a quebra definitiva é a do servidor.
 */
export const LARGURA_DO_CARACTERE: Record<FamiliaDeFonte, readonly [number, number]> = {
  'DejaVu Sans': [0.58, 0.64],
  'DejaVu Serif': [0.6, 0.66],
  'DejaVu Sans Mono': [0.6, 0.6],
  'Liberation Sans': [0.52, 0.56],
  'Liberation Serif': [0.48, 0.51],
  'Liberation Mono': [0.6, 0.6],
};

const larguraDoCaractere = (negrito: boolean, familia: FamiliaDeFonte = 'DejaVu Sans') =>
  (LARGURA_DO_CARACTERE[familia] ?? LARGURA_DO_CARACTERE['DejaVu Sans'])[negrito ? 1 : 0];

export const larguraEstimada = (
  texto: string,
  corpo: number,
  negrito = false,
  familia?: FamiliaDeFonte,
): number => texto.length * corpo * larguraDoCaractere(negrito, familia);

/** Só existe no navegador; sem ele (testes), vale a estimativa por caractere. */
let contexto: OffscreenCanvasRenderingContext2D | null | undefined;

/** Sobe quando uma fonte termina de carregar: quem mediu antes mede de novo. */
const fontesCarregadas = signal(0);

function telaDeMedida(): OffscreenCanvasRenderingContext2D | null {
  if (contexto === undefined) {
    contexto =
      typeof OffscreenCanvas === 'undefined' ? null : new OffscreenCanvas(1, 1).getContext('2d');
    if (contexto) {
      document.fonts.addEventListener('loadingdone', () => fontesCarregadas.update((n) => n + 1));
    }
  }
  return contexto;
}

/** A largura que a linha ocupa, medida com a fonte do cartão (a mesma do servidor). */
export function larguraMedida(
  texto: string,
  corpo: number,
  negrito: boolean,
  familia: FamiliaDeFonte = 'DejaVu Sans',
  italico = false,
): number {
  const tela = telaDeMedida();
  if (!tela) return larguraEstimada(texto, corpo, negrito, familia);
  fontesCarregadas();
  const estilo = `${italico ? 'italic ' : ''}${negrito ? 'bold ' : ''}`;
  tela.font = `${estilo}${corpo}px "SC ${familia}"`;
  return tela.measureText(texto).width;
}

/** Quantos caracteres do começo cabem (ao menos 1, menos que a palavra): a largura só cresce, então busca binária. */
function maiorPrefixo(palavra: string, cabe: (s: string) => boolean): number {
  let [cabem, naoCabem] = [1, palavra.length];
  while (naoCabem - cabem > 1) {
    const meio = (cabem + naoCabem) >> 1;
    if (cabe(palavra.slice(0, meio))) cabem = meio;
    else naoCabem = meio;
  }
  return cabem;
}

/** Quebra por palavra; palavra maior que a linha é partida. */
export function quebrarTexto(
  texto: string,
  largura: number,
  corpo: number,
  negrito: boolean,
  familia?: FamiliaDeFonte,
  italico = false,
): string[] {
  // A folga cobre o erro de ponto flutuante na divisão exata.
  const cabe = (s: string) => larguraMedida(s, corpo, negrito, familia, italico) <= largura + 0.01;
  return texto.split('\n').flatMap((paragrafo) => {
    const linhas: string[] = [];
    let atual = '';
    for (let palavra of paragrafo.split(' ')) {
      const junta = atual ? `${atual} ${palavra}` : palavra;
      if (cabe(junta)) {
        atual = junta;
        continue;
      }
      if (atual) linhas.push(atual);
      while (palavra.length > 1 && !cabe(palavra)) {
        const corte = maiorPrefixo(palavra, cabe);
        linhas.push(palavra.slice(0, corte));
        palavra = palavra.slice(corte);
      }
      atual = palavra;
    }
    linhas.push(atual);
    return linhas;
  });
}

export interface LinhaDeTexto {
  texto: string;
  /** Ponto de ancoragem: `x` conforme o alinhamento; `y` é o topo da linha. */
  x: number;
  y: number;
  caixa: Caixa;
}

/** Linhas que cabem na caixa, com margem de 2 mm, entrelinha 1,2 e alinhadas ao topo. */
export function linhasDoTexto(e: ElementoTexto | ElementoCaixaDeTexto): {
  linhas: LinhaDeTexto[];
  cortado: boolean;
} {
  const corpo = ptParaPontos(e.tamanhoFonte);
  const util = e.largura - 2 * MARGEM_DO_TEXTO;
  const alturaUtil = e.altura - 2 * MARGEM_DO_TEXTO;
  if (!e.texto.trim()) return { linhas: [], cortado: false };
  const todas = quebrarTexto(e.texto, util, corpo, e.negrito, e.familia, e.italico);
  const cabem = Math.max(0, Math.floor(alturaUtil / (corpo * ENTRELINHA)));
  const linhas = todas.slice(0, cabem).map((texto, i): LinhaDeTexto => {
    const largura = Math.min(util, larguraMedida(texto, corpo, e.negrito, e.familia, e.italico));
    const topo = e.y + MARGEM_DO_TEXTO + i * corpo * ENTRELINHA;
    const esquerda = e.x + MARGEM_DO_TEXTO;
    const x =
      e.alinhamento === 'esquerda'
        ? esquerda
        : e.alinhamento === 'centro'
          ? esquerda + util / 2
          : esquerda + util;
    const inicio =
      e.alinhamento === 'esquerda' ? x : e.alinhamento === 'centro' ? x - largura / 2 : x - largura;
    // O traço do sublinhado desce além do corpo e também é tinta.
    const altura = e.sublinhado ? corpo * 1.15 : corpo;
    return { texto, x, y: topo, caixa: { x: inicio, y: topo, largura, altura } };
  });
  return { linhas, cortado: todas.length > cabem };
}

export interface Tinta extends Caixa {
  elementoId: string;
  tipo:
    | 'borda'
    | 'preenchimento'
    | 'linha'
    | 'logo'
    | 'imagem'
    | 'glifos'
    | 'numero'
    | 'fundo-numeracao'
    | 'letra-cabecalho'
    | 'rotulo';
}

/** Traço interno: as quatro faixas da borda, para dentro da caixa. */
function borda(c: Caixa, espessura: number, elementoId: string): Tinta[] {
  if (espessura <= 0) return [];
  const e = Math.min(espessura, c.largura, c.altura);
  const faixa = (x: number, y: number, largura: number, altura: number): Tinta => ({
    x,
    y,
    largura,
    altura,
    elementoId,
    tipo: 'borda',
  });
  return [
    faixa(c.x, c.y, c.largura, e),
    faixa(c.x, c.y + c.altura - e, c.largura, e),
    faixa(c.x, c.y, e, c.altura),
    faixa(c.x + c.largura - e, c.y, e, c.altura),
  ];
}

/** O que o elemento imprime além das bolhas (usado nas regras de folga e de região do QR). */
export function caixasDeTinta(e: Elemento, bolha: Bolha): Tinta[] {
  const marcar = (tipo: Tinta['tipo'], c: Caixa): Tinta => ({ ...c, elementoId: e.id, tipo });
  const caixa = (l: { x: number; y: number; largura: number; altura: number }): Caixa => ({
    x: l.x,
    y: l.y,
    largura: l.largura,
    altura: l.altura,
  });
  // Texto quase branco não conta como tinta (a borda da caixa, sim).
  const glifos = (t: ElementoTexto | ElementoCaixaDeTexto): Tinta[] =>
    textoClaro(t.cor) ? [] : linhasDoTexto(t).linhas.map((l) => marcar('glifos', l.caixa));
  switch (e.tipo) {
    case 'Retangulo':
      return e.preenchimento === 'cinza'
        ? [marcar('preenchimento', caixa(e))]
        : borda(e, e.espessura, e.id);
    case 'CaixaDeTexto':
      return [...borda(e, e.espessura, e.id), ...glifos(e)];
    case 'Texto':
      return glifos(e);
    case 'Linha':
      return [marcar('linha', caixaDaLinha(e))];
    case 'Logo':
      return [marcar('logo', caixa(e))];
    // A caixa toda: ajustada à proporção, a imagem só ocupa menos do que isto.
    case 'Imagem':
      return [marcar('imagem', caixa(e))];
    case 'GradeDeQuestoes':
      return [
        ...numerosDaGrade(e, bolha.raio).map((r) => marcar('numero', r.caixa)),
        ...fundosDaNumeracao(e, bolha.raio).map((c) => marcar('fundo-numeracao', c)),
        ...letrasDoCabecalho(e, bolha.raio).map((r) => marcar('letra-cabecalho', r.caixa)),
      ];
    case 'QuadroDeFlags':
      return rotulosDeFlags(e, bolha.raio).map((r) => marcar('rotulo', r.caixa));
    default:
      return [];
  }
}

export function unir(caixas: Caixa[]): Caixa | null {
  if (!caixas.length) return null;
  const x = Math.min(...caixas.map((c) => c.x));
  const y = Math.min(...caixas.map((c) => c.y));
  return {
    x,
    y,
    largura: Math.max(...caixas.map((c) => c.x + c.largura)) - x,
    altura: Math.max(...caixas.map((c) => c.y + c.altura)) - y,
  };
}

/** Contorno do elemento na página, com bolhas, números e rótulos. */
export function caixaDoElemento(e: Elemento, bolha: Bolha, perfil: PerfilDoDesenho): Caixa {
  switch (e.tipo) {
    case 'Linha':
      return caixaDaLinha(e);
    case 'Imagem':
      return { x: e.x, y: e.y, largura: e.largura, altura: e.altura };
    case 'GradeDeQuestoes':
    case 'QuadroDeFlags':
    case 'CodigoDeficiencia': {
      const r = bolha.raio;
      const circulos = bolhasDoElemento(e, perfil).map((b) => ({
        x: b.x - r,
        y: b.y - r,
        largura: 2 * r,
        altura: 2 * r,
      }));
      return (
        unir([...circulos, ...caixasDeTinta(e, bolha)]) ?? {
          x: e.x - r,
          y: e.y - r,
          largura: 2 * r,
          altura: 2 * r,
        }
      );
    }
    default:
      return { x: e.x, y: e.y, largura: e.largura, altura: e.altura };
  }
}

/** Distância do ponto à caixa (0 dentro dela). */
export function distanciaAteCaixa(x: number, y: number, c: Caixa): number {
  return Math.hypot(
    Math.max(c.x - x, 0, x - c.x - c.largura),
    Math.max(c.y - y, 0, y - c.y - c.altura),
  );
}

export const sobrepoem = (a: Caixa, b: Caixa): boolean =>
  a.x < b.x + b.largura && b.x < a.x + a.largura && a.y < b.y + b.altura && b.y < a.y + a.altura;

/** Passos entre linhas e colunas de uma grade de código, no perfil. */
export const linhasDoCodigo = (e: ElementoCodigoDeficiencia, perfil: PerfilDoDesenho): number =>
  Math.ceil(perfil.letrasCodigo.length / Math.max(1, perfil.porLinha));

/** Folga do disco branco sob cada bolha quando há fundo ou marca d'água (contrato). */
export const raioDeLimpeza = (bolha: Bolha): number => 1.6 * bolha.raio + 8;

export interface Limpeza {
  discos: { x: number; y: number; raio: number }[];
  regioes: Caixa[];
}

/**
 * O que é apagado do fundo e da marca antes dos componentes: um disco sob cada bolha e a região
 * do QR. Sem fundo nem marca não há o que limpar.
 */
export function limpeza(documento: DocumentoDesenho, perfil: PerfilDoDesenho): Limpeza {
  const { fundo, marcaDagua } = documento.pagina;
  if ((!fundo || fundo.tipo === 'nenhum') && !marcaDagua) return { discos: [], regioes: [] };
  const raio = raioDeLimpeza(documento.bolha);
  return {
    discos: documento.elementos.flatMap((e) =>
      bolhasDoElemento(e, perfil).map((b) => ({ x: b.x, y: b.y, raio })),
    ),
    regioes: documento.elementos.flatMap((e) =>
      e.tipo === 'Qr' ? [{ x: e.x, y: e.y, largura: e.largura, altura: e.altura }] : [],
    ),
  };
}

/** Caixa da marca d'água antes da rotação: largura em % da página, altura pela proporção. */
export function caixaDaMarca(
  marca: MarcaDagua,
  pagina: Pagina,
  imagem: { largura: number; altura: number },
): Caixa {
  const largura = (pagina.largura * marca.escala) / 100;
  const altura = (largura * imagem.altura) / Math.max(1, imagem.largura);
  const centro = marca.centro ?? { x: pagina.largura / 2, y: pagina.altura / 2 };
  return { x: centro.x - largura / 2, y: centro.y - altura / 2, largura, altura };
}
