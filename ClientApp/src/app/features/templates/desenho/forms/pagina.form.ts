/*
 * Fundo e marca d'água da página. As imagens são escolhidas fora do formulário; aqui ficam o
 * tipo, a cor e os números, nas unidades da tela (% e mm).
 */
import { FundoDaPagina, MarcaDagua, Pagina, TipoDeFundo } from '../../models/desenho.model';
import { ALTURA_PAGINA, LARGURA_PAGINA } from '../utils/geometria';
import { Definicao, PropriedadesForm } from './propriedades.form';

export const COR_DE_FUNDO_PADRAO = '#f5f5f5';
export const OPACIDADE_DO_FUNDO = 0.3;
export const MARCA_PADRAO = { opacidade: 0.15, escala: 50, rotacao: 0 } as const;

const TIPO: Definicao = {
  nome: 'tipo',
  rotulo: 'Fundo',
  tipo: 'escolha',
  opcoes: [
    { valor: 'nenhum', rotulo: 'Nenhum' },
    { valor: 'cor', rotulo: 'Cor' },
    { valor: 'imagem', rotulo: 'Imagem' },
  ],
};

const DO_TIPO: Record<TipoDeFundo, Definicao[]> = {
  nenhum: [],
  cor: [{ nome: 'cor', rotulo: 'Cor do fundo', tipo: 'cor', ajuda: 'Use uma cor clara.' }],
  imagem: [
    {
      nome: 'opacidade',
      rotulo: 'Opacidade do fundo (%)',
      tipo: 'percentual',
      limites: [0, 50],
    },
  ],
};

export class FundoForm extends PropriedadesForm {
  /** `tipo` é o escolhido na tela: "imagem" ainda sem imagem não está no documento. */
  constructor(
    private readonly tipoNaTela: TipoDeFundo,
    fundo?: FundoDaPagina,
  ) {
    super([TIPO, ...DO_TIPO[tipoNaTela]], {
      tipo: tipoNaTela,
      cor: fundo?.cor ?? COR_DE_FUNDO_PADRAO,
      opacidade: fundo?.opacidade ?? OPACIDADE_DO_FUNDO,
    });
  }

  get tipoEscolhido(): TipoDeFundo {
    return this.controls['tipo'].value as TipoDeFundo;
  }

  /** O fundo a gravar; `undefined` enquanto falta a imagem ou há campo inválido. */
  fundo(imagemId?: string): FundoDaPagina | null | undefined {
    const tipo = this.tipoEscolhido;
    if (tipo === 'nenhum') return null;
    // Trocado o tipo, os campos ainda são os do tipo anterior: valem os padrões.
    const mudou = tipo !== this.tipoNaTela;
    if (!mudou && this.invalid) return undefined;
    const valores = mudou ? {} : this.alteracoes();
    if (tipo === 'cor') {
      return { tipo, cor: (valores['cor'] as string | undefined) ?? COR_DE_FUNDO_PADRAO };
    }
    if (!imagemId) return undefined;
    const opacidade = (valores['opacidade'] as number | undefined) ?? OPACIDADE_DO_FUNDO;
    return { tipo, imagemId, opacidade };
  }
}

export class MarcaForm extends PropriedadesForm {
  constructor(private readonly marca: MarcaDagua) {
    super(
      [
        { nome: 'opacidade', rotulo: 'Opacidade (%)', tipo: 'percentual', limites: [5, 50] },
        { nome: 'escala', rotulo: 'Largura (% da página)', tipo: 'inteiro', limites: [10, 100] },
        { nome: 'rotacao', rotulo: 'Rotação (graus)', tipo: 'inteiro', limites: [-90, 90] },
        {
          nome: 'x',
          rotulo: 'Centro X (mm)',
          tipo: 'medida',
          limites: [0, LARGURA_PAGINA],
          opcional: true,
          ajuda: 'Vazio: centro da página.',
        },
        {
          nome: 'y',
          rotulo: 'Centro Y (mm)',
          tipo: 'medida',
          limites: [0, ALTURA_PAGINA],
          opcional: true,
        },
      ],
      { ...marca, x: marca.centro?.x, y: marca.centro?.y },
    );
  }

  /** A marca com os valores da tela; `undefined` com campo inválido. */
  valor(): MarcaDagua | undefined {
    if (this.invalid) return undefined;
    const { opacidade, escala, rotacao, x, y } = this.alteracoes() as Record<
      string,
      number | undefined
    >;
    const centro =
      x === undefined && y === undefined
        ? undefined
        : { x: x ?? LARGURA_PAGINA / 2, y: y ?? ALTURA_PAGINA / 2 };
    return {
      imagemId: this.marca.imagemId,
      opacidade: opacidade!,
      escala: escala!,
      rotacao: rotacao!,
      ...(centro ? { centro } : {}),
    };
  }
}

export const tipoDeFundo = (pagina: Pagina): TipoDeFundo => pagina.fundo?.tipo ?? 'nenhum';
