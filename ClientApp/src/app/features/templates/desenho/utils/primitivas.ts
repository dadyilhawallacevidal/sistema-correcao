/* Traduz um elemento do documento nos retângulos, círculos e textos que a tela desenha. */
import {
  Bolha,
  Elemento,
  FamiliaDeFonte,
  PerfilDoDesenho,
} from '../../models/desenho.model';
import { NOME_DO_CAMPO, NOME_DO_DONO } from './elementos';
import {
  Caixa,
  bolhasDoElemento,
  caixaDaLinha,
  fundosDaNumeracao,
  larguraEstimada,
  letrasDoCabecalho,
  linhasDoTexto,
  numerosDaGrade,
  ptParaPontos,
  rotulosDeFlags,
  RotuloImpresso,
} from './geometria';

export type ClasseDeTinta = 'traco' | 'cinza' | 'fundo-numeracao' | 'regiao' | 'logo';

export interface Retangulo extends Caixa {
  classe: ClasseDeTinta;
}

export interface Circulo {
  x: number;
  y: number;
  raio: number;
  espessura: number;
  /** Sem valor: a tinta preta da página. */
  cor?: string;
}

export interface Escrita {
  x: number;
  /** Centro vertical. */
  y: number;
  texto: string;
  corpo: number;
  ancora: 'start' | 'middle' | 'end';
  negrito: boolean;
  classe: 'impresso' | 'na-bolha' | 'guia';
  /* Só nos textos do usuário; nos demais valem os da página. */
  familia?: string;
  italico?: boolean;
  sublinhado?: boolean;
  cor?: string;
}

/** O preto é a tinta padrão da página; só outra cor é aplicada por cima. */
const corPropria = (cor: string | undefined): string | undefined =>
  cor && cor !== '#000000' ? cor : undefined;

/** `font-family` da fonte servida pelo backend, com a instalada como reserva. */
export const familiaCss = (familia: FamiliaDeFonte): string => `'SC ${familia}', '${familia}'`;

export interface Figura extends Caixa {
  imagemId: string;
  opacidade: number;
  proporcao: 'xMidYMid meet' | 'none';
}

export interface Primitivas {
  imagens: Figura[];
  retangulos: Retangulo[];
  circulos: Circulo[];
  textos: Escrita[];
}

const retangulo = (c: Caixa, classe: ClasseDeTinta): Retangulo => ({
  x: c.x,
  y: c.y,
  largura: c.largura,
  altura: c.altura,
  classe,
});

/** Traço interno: o contorno é feito de quatro faixas dentro da caixa. */
function contorno(c: Caixa, espessura: number): Retangulo[] {
  const e = Math.min(espessura, c.largura, c.altura);
  if (e <= 0) return [];
  return [
    { x: c.x, y: c.y, largura: c.largura, altura: e },
    { x: c.x, y: c.y + c.altura - e, largura: c.largura, altura: e },
    { x: c.x, y: c.y, largura: e, altura: c.altura },
    { x: c.x + c.largura - e, y: c.y, largura: e, altura: c.altura },
  ].map((f) => retangulo(f, 'traco'));
}

/** O texto é reduzido para caber na caixa fixa. */
function impresso(r: RotuloImpresso): Escrita {
  const { caixa, ancora, texto } = r;
  const corpo = Math.min(caixa.altura, caixa.largura / Math.max(1, larguraEstimada(texto, 1)));
  const x =
    ancora === 'start' ? caixa.x : ancora === 'end' ? caixa.x + caixa.largura : caixa.x + caixa.largura / 2;
  return { x, y: caixa.y + caixa.altura / 2, texto, corpo, ancora, negrito: false, classe: 'impresso' };
}

const guia = (c: Caixa, texto: string): Escrita => ({
  x: c.x + c.largura / 2,
  y: c.y + c.altura / 2,
  texto,
  corpo: Math.min(c.altura * 0.6, c.largura / Math.max(1, larguraEstimada(texto, 1)), 60),
  ancora: 'middle',
  negrito: false,
  classe: 'guia',
});

export function primitivas(e: Elemento, bolha: Bolha, perfil: PerfilDoDesenho): Primitivas {
  const p: Primitivas = { imagens: [], retangulos: [], circulos: [], textos: [] };
  switch (e.tipo) {
    // QR e campos do aluno não saem no master: aparecem só como região.
    case 'Qr':
      p.retangulos.push(retangulo(e, 'regiao'));
      p.textos.push(guia(e, 'QR'));
      break;
    case 'CampoAluno':
      p.retangulos.push(retangulo(e, 'regiao'));
      p.textos.push({
        ...guia(e, NOME_DO_CAMPO[e.campo]),
        x: e.x + 8,
        ancora: 'start',
        corpo: Math.min(e.altura, ptParaPontos(e.tamanhoFonte)),
      });
      break;
    case 'Retangulo':
      if (e.preenchimento === 'cinza') p.retangulos.push(retangulo(e, 'cinza'));
      p.retangulos.push(...contorno(e, e.espessura));
      break;
    case 'CaixaDeTexto':
    case 'Texto': {
      if (e.tipo === 'CaixaDeTexto') p.retangulos.push(...contorno(e, e.espessura));
      const corpo = ptParaPontos(e.tamanhoFonte);
      const ancora = ({ esquerda: 'start', centro: 'middle', direita: 'end' } as const)[e.alinhamento];
      p.textos.push(
        ...linhasDoTexto(e).linhas.map(
          (l): Escrita => ({
            x: l.x,
            y: l.y + corpo / 2,
            texto: l.texto,
            corpo,
            ancora,
            negrito: e.negrito,
            classe: 'impresso',
            familia: familiaCss(e.familia ?? 'DejaVu Sans'),
            italico: e.italico,
            sublinhado: e.sublinhado,
            cor: e.cor,
          }),
        ),
      );
      break;
    }
    case 'Linha':
      p.retangulos.push(retangulo(caixaDaLinha(e), 'traco'));
      break;
    case 'Logo':
      p.retangulos.push(retangulo(e, 'logo'));
      p.textos.push(guia(e, NOME_DO_DONO[e.dono]));
      break;
    // Explícito: no padrão, a imagem viraria um grupo de bolhas vazio e sumiria da página.
    case 'Imagem':
      p.imagens.push({
        x: e.x,
        y: e.y,
        largura: e.largura,
        altura: e.altura,
        imagemId: e.imagemId,
        opacidade: e.opacidade,
        proporcao: e.manterProporcao ? 'xMidYMid meet' : 'none',
      });
      break;
    default: {
      const { raio, espessura } = bolha;
      const bolhas = bolhasDoElemento(e, perfil);
      const cor = corPropria(
        e.tipo === 'GradeDeQuestoes' || e.tipo === 'QuadroDeFlags' || e.tipo === 'CodigoDeficiencia'
          ? e.corBolha
          : undefined,
      );
      p.circulos.push(
        ...bolhas.map((b) => ({ x: b.x, y: b.y, raio, espessura, ...(cor && { cor }) })),
      );
      const comLetra =
        (e.tipo === 'GradeDeQuestoes' && e.letraNaBolha) ||
        (e.tipo === 'CodigoDeficiencia' && e.rotulos);
      if (comLetra) {
        p.textos.push(
          ...bolhas.map(
            (b): Escrita => ({
              x: b.x,
              y: b.y,
              texto: b.letra,
              corpo: 0.9 * raio,
              ancora: 'middle',
              negrito: false,
              classe: 'na-bolha',
            }),
          ),
        );
      }
      if (e.tipo === 'GradeDeQuestoes') {
        const corDoNumero = corPropria(e.corNumeracao);
        p.retangulos.push(
          ...fundosDaNumeracao(e, raio).map((c) => retangulo(c, 'fundo-numeracao')),
        );
        p.textos.push(
          ...numerosDaGrade(e, raio).map((r) => ({
            ...impresso(r),
            ...(corDoNumero && { cor: corDoNumero }),
          })),
        );
        p.textos.push(...letrasDoCabecalho(e, raio).map(impresso));
      }
      if (e.tipo === 'QuadroDeFlags') p.textos.push(...rotulosDeFlags(e, raio).map(impresso));
    }
  }
  return p;
}
