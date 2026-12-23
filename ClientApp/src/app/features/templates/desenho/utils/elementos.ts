/* Limites do contrato (desenho-v1.md), nomes dos componentes e valores iniciais. */
import {
  CampoDoAluno,
  DocumentoDesenho,
  DonoDoLogo,
  EstiloDoTexto,
  FamiliaDeFonte,
  ImagemDoDesenho,
  Elemento,
  ElementoGradeDeQuestoes,
  PerfilDoDesenho,
  TipoElemento,
} from '../../models/desenho.model';
import familias from '../../../../../assets/familias-de-fonte.json';
import { totalDeQuestoes } from './geometria';

/** Lista fechada, também conferida pelo backend contra o mesmo arquivo. */
export const FAMILIAS = familias as FamiliaDeFonte[];

export const LIMITES = {
  maximoDeElementos: 200,
  maximoDeCaracteres: 20_000,
  raio: [14, 44],
  /** `espessura / raio` da bolha. */
  razaoDoTraco: [0.06, 0.25],
  qr: [300, 1200],
  minimoDaCaixa: 8,
  espessuraDoTraco: [1, 40],
  espessuraDaBorda: [0, 40],
  fonteDoTexto: [6, 72],
  fonteDoCampo: [6, 24],
  texto: 2000,
  rotulo: 60,
  colunas: [1, 10],
  questoesPorColuna: [1, 100],
  primeiraQuestao: [1, 200],
  alternativas: [2, 10],
  itensDoQuadro: [1, 8],
} as const;

/** O que conta para o limite de texto do cartão: textos e rótulos de flags. */
export const totalDeCaracteres = (elementos: readonly Elemento[]): number =>
  elementos.reduce((soma, e) => {
    if (e.tipo === 'Texto' || e.tipo === 'CaixaDeTexto') return soma + (e.texto?.length ?? 0);
    if (e.tipo === 'QuadroDeFlags') {
      return soma + e.itens.reduce((s, i) => s + (i.rotulo?.length ?? 0), 0);
    }
    return soma;
  }, 0);

export const NOME_DO_CAMPO: Record<CampoDoAluno, string> = {
  Nome: 'Nome do aluno',
  Matricula: 'Matrícula',
  Turma: 'Turma',
  Unidade: 'Unidade',
};

export const NOME_DO_DONO: Record<DonoDoLogo, string> = {
  Cliente: 'Logo do cliente',
  Empresa: 'Logo da empresa',
};

export const NOME_DO_TIPO: Record<TipoElemento, string> = {
  Qr: 'QR Code',
  Retangulo: 'Retângulo',
  CaixaDeTexto: 'Caixa de texto',
  Linha: 'Linha',
  Texto: 'Texto',
  Logo: 'Logo',
  CampoAluno: 'Campo do aluno',
  GradeDeQuestoes: 'Grade de questões',
  QuadroDeFlags: 'Quadro de flags',
  CodigoDeficiencia: 'Código de deficiência',
  Imagem: 'Imagem',
};

export const ESTILO_PADRAO: Readonly<EstiloDoTexto> = {
  familia: 'DejaVu Sans',
  negrito: false,
  italico: false,
  sublinhado: false,
  cor: '#000000',
};

/** Maior lado, em pontos, de uma imagem recém-inserida. */
const LADO_DA_IMAGEM_NOVA = 600;

/** Ids distintos das imagens do documento: componentes, fundo e marca d'água. */
export function imagensReferenciadas(documento: DocumentoDesenho): string[] {
  const { fundo, marcaDagua } = documento.pagina;
  const ids = [
    ...documento.elementos.flatMap((e) => (e.tipo === 'Imagem' ? [e.imagemId] : [])),
    ...(fundo?.tipo === 'imagem' && fundo.imagemId ? [fundo.imagemId] : []),
    ...(marcaDagua ? [marcaDagua.imagemId] : []),
  ];
  return [...new Set(ids)];
}

/** Com fundo, marca d'água ou `Imagem`, a conferência da leitura bloqueia a publicação. */
export const exigeConferenciaBloqueante = (documento: DocumentoDesenho): boolean =>
  (documento.pagina.fundo?.tipo ?? 'nenhum') !== 'nenhum' ||
  !!documento.pagina.marcaDagua ||
  documento.elementos.some((e) => e.tipo === 'Imagem');

/** Rótulo sugerido para os nomes de flag das versões do .txt; o texto impresso é livre. */
const ROTULO_DA_FLAG: Record<string, string> = {
  ausente: 'Ausente',
  deficiente: 'Deficiente',
  abandono: 'Abandono',
  transferido: 'Transferido',
  presenteNaoRespondeu: 'Presente, não respondeu',
  respondeuNaoCartao: 'Não respondeu no cartão',
  professorTransferido: 'Professor transferido',
  laudadoNaoRealizou: 'Laudado não realizou',
  laudadoRealizou: 'Laudado realizou',
};

export const rotuloDaFlag = (nome: string): string => ROTULO_DA_FLAG[nome] ?? nome;

export function nomeDoElemento(e: Elemento): string {
  switch (e.tipo) {
    case 'CampoAluno':
      return NOME_DO_CAMPO[e.campo];
    case 'Logo':
      return NOME_DO_DONO[e.dono];
    case 'GradeDeQuestoes':
      return `Grade ${e.primeiraQuestao}–${e.primeiraQuestao + totalDeQuestoes(e) - 1}`;
    case 'Imagem':
      return NOME_DO_TIPO.Imagem;
    default:
      return NOME_DO_TIPO[e.tipo];
  }
}

/** O que a paleta oferece: um componente, já com o campo ou o dono. */
export interface ItemDaPaleta {
  chave: string;
  rotulo: string;
  tipo: TipoElemento;
  campo?: CampoDoAluno;
  dono?: DonoDoLogo;
  /** Só `Imagem`: a escolhida no painel de imagens. */
  imagem?: Pick<ImagemDoDesenho, 'imagemId' | 'largura' | 'altura'>;
}

const item = (chave: string, tipo: TipoElemento, extra: Partial<ItemDaPaleta> = {}) => ({
  chave,
  tipo,
  rotulo: NOME_DO_TIPO[tipo],
  ...extra,
});

export const PALETA: { grupo: string; itens: ItemDaPaleta[] }[] = [
  {
    grupo: 'Identificação',
    itens: [
      item('qr', 'Qr'),
      ...(Object.keys(NOME_DO_CAMPO) as CampoDoAluno[]).map((campo) =>
        item(campo.toLowerCase(), 'CampoAluno', { campo, rotulo: NOME_DO_CAMPO[campo] }),
      ),
    ],
  },
  {
    grupo: 'Respostas',
    itens: [
      item('grade', 'GradeDeQuestoes'),
      item('flags', 'QuadroDeFlags'),
      item('codigo', 'CodigoDeficiencia'),
    ],
  },
  {
    grupo: 'Visual',
    itens: [
      item('retangulo', 'Retangulo'),
      item('caixa', 'CaixaDeTexto'),
      item('linha', 'Linha'),
      item('texto', 'Texto'),
      item('logo-cliente', 'Logo', { dono: 'Cliente', rotulo: NOME_DO_DONO.Cliente }),
      item('logo-empresa', 'Logo', { dono: 'Empresa', rotulo: NOME_DO_DONO.Empresa }),
    ],
  },
];

export interface ContextoDeInsercao {
  qtdQuestoes: number;
  qtdAlternativas: number;
  perfil: PerfilDoDesenho;
  existentes: readonly Elemento[];
}

/** Posição de quem é inserido pelo clique, sem ponto de soltura. */
const POSICAO_PADRAO: Record<string, { x: number; y: number }> = {
  qr: { x: 100, y: 100 },
  nome: { x: 700, y: 180 },
  matricula: { x: 700, y: 270 },
  turma: { x: 700, y: 350 },
  unidade: { x: 700, y: 430 },
  grade: { x: 306, y: 1600 },
  flags: { x: 192, y: 900 },
  codigo: { x: 1500, y: 900 },
  retangulo: { x: 100, y: 700 },
  caixa: { x: 1300, y: 540 },
  linha: { x: 100, y: 1450 },
  texto: { x: 700, y: 60 },
  'logo-cliente': { x: 700, y: 560 },
  'logo-empresa': { x: 1700, y: 560 },
};

export const posicaoPadrao = (chave: string): { x: number; y: number } =>
  POSICAO_PADRAO[chave] ?? { x: 100, y: 100 };

export function idLivre(base: string, existentes: readonly Elemento[]): string {
  const usados = new Set(existentes.map((e) => e.id));
  const raiz = base.replace(/-\d+$/, '').slice(0, 34);
  if (!usados.has(raiz)) return raiz;
  for (let n = 2; ; n++) {
    const id = `${raiz}-${n}`;
    if (!usados.has(id)) return id;
  }
}

function grade(c: ContextoDeInsercao): Omit<ElementoGradeDeQuestoes, 'id' | 'x' | 'y'> {
  const grades = c.existentes.filter((e) => e.tipo === 'GradeDeQuestoes');
  const usadas = grades.reduce((soma, g) => soma + totalDeQuestoes(g), 0);
  const primeiraQuestao = Math.min(
    200,
    Math.max(1, ...grades.map((g) => g.primeiraQuestao + totalDeQuestoes(g))),
  );
  const restante = c.qtdQuestoes - usadas > 0 ? c.qtdQuestoes - usadas : c.qtdQuestoes;
  const colunas = Math.min(4, Math.max(restante > 20 ? 2 : 1, Math.ceil(restante / 25)));
  const questoesPorColuna = Math.min(100, Math.ceil(restante / colunas));
  const passoAlternativa = 84;
  return {
    tipo: 'GradeDeQuestoes',
    colunas,
    questoesPorColuna,
    ...(colunas * questoesPorColuna === restante ? {} : { quantidade: restante }),
    primeiraQuestao,
    alternativas: c.qtdAlternativas,
    passoAlternativa,
    passoQuestao: 85,
    passoColuna: passoAlternativa * (c.qtdAlternativas - 1) + 309,
    numeracao: true,
    letraNaBolha: false,
    cabecalhoDeLetras: true,
  };
}

function itensDoQuadro(c: ContextoDeInsercao) {
  const usados = new Set(
    c.existentes.flatMap((e) => (e.tipo === 'QuadroDeFlags' ? e.itens.map((i) => i.nome) : [])),
  );
  const livres = c.perfil.flags.filter((n) => !usados.has(n));
  const nomes = (livres.length ? livres : c.perfil.flags).slice(0, LIMITES.itensDoQuadro[1]);
  return (nomes.length ? nomes : ['ausente']).map((nome) => ({ nome, rotulo: rotuloDaFlag(nome) }));
}

/** Elemento novo com os valores iniciais, em `(x, y)`. */
export function elementoNovo(
  escolhido: ItemDaPaleta,
  c: ContextoDeInsercao,
  x: number,
  y: number,
): Elemento {
  const base = { id: idLivre(escolhido.chave, c.existentes), x, y };
  switch (escolhido.tipo) {
    case 'Qr':
      return { ...base, tipo: 'Qr', largura: 540, altura: 540 };
    case 'CampoAluno': {
      const campo = escolhido.campo ?? 'Nome';
      const largura = { Nome: 1600, Matricula: 700, Turma: 900, Unidade: 1600 }[campo];
      const altura = campo === 'Nome' ? 70 : 60;
      return { ...base, tipo: 'CampoAluno', campo, largura, altura, tamanhoFonte: 11 };
    }
    case 'GradeDeQuestoes':
      return { ...base, ...grade(c) };
    case 'QuadroDeFlags':
      return { ...base, tipo: 'QuadroDeFlags', passoY: 85, larguraRotulo: 500, itens: itensDoQuadro(c) };
    case 'CodigoDeficiencia':
      return { ...base, tipo: 'CodigoDeficiencia', passoX: 84, passoY: 85, rotulos: true };
    case 'Retangulo':
      return {
        ...base,
        tipo: 'Retangulo',
        largura: 600,
        altura: 300,
        espessura: 3,
        preenchimento: 'nenhum',
      };
    case 'CaixaDeTexto':
      return {
        ...base,
        tipo: 'CaixaDeTexto',
        largura: 900,
        altura: 250,
        espessura: 3,
        texto: 'Preencha toda a bolha com caneta preta.',
        tamanhoFonte: 10,
        ...ESTILO_PADRAO,
        alinhamento: 'esquerda',
      };
    case 'Linha':
      return { ...base, tipo: 'Linha', comprimento: 1200, orientacao: 'horizontal', espessura: 4 };
    case 'Texto':
      return {
        ...base,
        tipo: 'Texto',
        largura: 1400,
        altura: 140,
        texto: 'Cartão-resposta',
        tamanhoFonte: 16,
        ...ESTILO_PADRAO,
        negrito: true,
        alinhamento: 'centro',
      };
    case 'Logo':
      return { ...base, tipo: 'Logo', largura: 500, altura: 200, dono: escolhido.dono ?? 'Cliente' };
    case 'Imagem': {
      const { imagemId, largura, altura } = escolhido.imagem!;
      const fator = Math.min(1, LADO_DA_IMAGEM_NOVA / Math.max(largura, altura));
      return {
        ...base,
        tipo: 'Imagem',
        imagemId,
        largura: Math.max(LIMITES.minimoDaCaixa, Math.round(largura * fator)),
        altura: Math.max(LIMITES.minimoDaCaixa, Math.round(altura * fator)),
        opacidade: 1,
        manterProporcao: true,
      };
    }
  }
}
