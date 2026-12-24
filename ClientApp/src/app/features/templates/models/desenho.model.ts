/*
 * Documento do desenho, versão 2 (specs/002-editor-estilo-fundo-importacao/contracts/desenho-v2.md,
 * sobre a versão 1 da feature 001), e API do desenho (contracts/api-desenho-v2.md). Unidade: pontos do master (2480 × 3508), sempre inteiros;
 * `tamanhoFonte` em pt.
 */
import { CampoPosicao } from './templates.model';

export type TipoElemento =
  | 'Qr'
  | 'Retangulo'
  | 'CaixaDeTexto'
  | 'Linha'
  | 'Texto'
  | 'Logo'
  | 'CampoAluno'
  | 'GradeDeQuestoes'
  | 'QuadroDeFlags'
  | 'CodigoDeficiencia'
  | 'Imagem';

export type CampoDoAluno = Exclude<CampoPosicao, 'Qr'>;
export type DonoDoLogo = 'Cliente' | 'Empresa';
export type Alinhamento = 'esquerda' | 'centro' | 'direita';
export type Orientacao = 'horizontal' | 'vertical';
export type Preenchimento = 'nenhum' | 'cinza';
/** Lista fechada; a mesma de `assets/familias-de-fonte.json`. */
export type FamiliaDeFonte =
  | 'DejaVu Sans'
  | 'DejaVu Serif'
  | 'DejaVu Sans Mono'
  | 'Liberation Sans'
  | 'Liberation Serif'
  | 'Liberation Mono';

/** Estilo comum a `Texto` e `CaixaDeTexto`. Ausentes (documento 1) valem os padrões do contrato. */
export interface EstiloDoTexto {
  familia?: FamiliaDeFonte;
  negrito: boolean;
  italico?: boolean;
  sublinhado?: boolean;
  /** `#rrggbb`. */
  cor?: string;
}

interface ElementoBase {
  /** 1..40 de `[A-Za-z0-9_-]`, único no documento. */
  id: string;
  /** Caixas: canto superior esquerdo. Grade, flags e código: centro da primeira bolha. */
  x: number;
  y: number;
}

export interface ElementoQr extends ElementoBase {
  tipo: 'Qr';
  largura: number;
  altura: number;
}

export interface ElementoRetangulo extends ElementoBase {
  tipo: 'Retangulo';
  largura: number;
  altura: number;
  espessura: number;
  preenchimento: Preenchimento;
}

export interface ElementoCaixaDeTexto extends ElementoBase, EstiloDoTexto {
  tipo: 'CaixaDeTexto';
  largura: number;
  altura: number;
  /** 0 = sem borda. */
  espessura: number;
  texto: string;
  tamanhoFonte: number;
  alinhamento: Alinhamento;
}

export interface ElementoLinha extends ElementoBase {
  tipo: 'Linha';
  comprimento: number;
  orientacao: Orientacao;
  espessura: number;
}

export interface ElementoTexto extends ElementoBase, EstiloDoTexto {
  tipo: 'Texto';
  largura: number;
  altura: number;
  texto: string;
  tamanhoFonte: number;
  alinhamento: Alinhamento;
}

export interface ElementoLogo extends ElementoBase {
  tipo: 'Logo';
  largura: number;
  altura: number;
  dono: DonoDoLogo;
}

export interface ElementoCampoAluno extends ElementoBase {
  tipo: 'CampoAluno';
  campo: CampoDoAluno;
  largura: number;
  altura: number;
  tamanhoFonte: number;
}

export interface ElementoGradeDeQuestoes extends ElementoBase {
  tipo: 'GradeDeQuestoes';
  colunas: number;
  questoesPorColuna: number;
  /** Sem valor: `colunas × questoesPorColuna`; só a última coluna pode ficar incompleta. */
  quantidade?: number;
  primeiraQuestao: number;
  alternativas: number;
  passoAlternativa: number;
  passoQuestao: number;
  passoColuna: number;
  numeracao: boolean;
  letraNaBolha: boolean;
  cabecalhoDeLetras: boolean;
  /** Ausentes valem `nenhum` e `#000000` (0.4.1). */
  fundoNumeracao?: 'nenhum' | 'cinza';
  corBolha?: string;
  corNumeracao?: string;
}

export interface ItemDeFlag {
  /** Nome usado na correção; vem da versão do .txt, pela ordem. */
  nome: string;
  /** Texto impresso, 0..60. */
  rotulo: string;
}

export interface ElementoQuadroDeFlags extends ElementoBase {
  tipo: 'QuadroDeFlags';
  passoY: number;
  larguraRotulo: number;
  itens: ItemDeFlag[];
  corBolha?: string;
}

export interface ElementoCodigoDeficiencia extends ElementoBase {
  tipo: 'CodigoDeficiencia';
  passoX: number;
  passoY: number;
  rotulos: boolean;
  corBolha?: string;
}

export interface ElementoImagem extends ElementoBase {
  tipo: 'Imagem';
  largura: number;
  altura: number;
  imagemId: string;
  /** 0,05..1, até duas casas. */
  opacidade: number;
  /** Verdadeiro: inteira e centrada na caixa; falso: esticada. */
  manterProporcao: boolean;
}

export type Elemento =
  | ElementoQr
  | ElementoRetangulo
  | ElementoCaixaDeTexto
  | ElementoLinha
  | ElementoTexto
  | ElementoLogo
  | ElementoCampoAluno
  | ElementoGradeDeQuestoes
  | ElementoQuadroDeFlags
  | ElementoCodigoDeficiencia
  | ElementoImagem;

export interface Bolha {
  raio: number;
  espessura: number;
}

export type TipoDeFundo = 'nenhum' | 'cor' | 'imagem';

export interface FundoDaPagina {
  tipo: TipoDeFundo;
  /** Só em `cor`. */
  cor?: string;
  /** Só em `imagem`. */
  imagemId?: string;
  /** Só em `imagem`: 0..0,5. */
  opacidade?: number;
}

export interface MarcaDagua {
  imagemId: string;
  /** 0,05..0,5. */
  opacidade: number;
  /** 10..100, % da largura da página. */
  escala: number;
  /** −90..90 graus, horário. */
  rotacao: number;
  /** Sem valor: o centro da página. */
  centro?: { x: number; y: number };
}

export interface Pagina {
  largura: number;
  altura: number;
  /** Ausente ou `null` = `{ tipo: 'nenhum' }`. */
  fundo?: FundoDaPagina | null;
  marcaDagua?: MarcaDagua | null;
}

export interface DocumentoDesenho {
  versaoEsquema: 2;
  pagina: Pagina;
  bolha: Bolha;
  /** Na ordem de pintura: o último fica por cima. */
  elementos: Elemento[];
}

/* ---------- API ---------- */

export interface PerfilDoDesenho {
  flags: string[];
  letrasCodigo: string;
  porLinha: number;
}

export interface LogosDisponiveis {
  cliente: boolean;
  empresa: boolean;
}

export interface ProblemaDesenho {
  codigo: string;
  mensagem: string;
  elementoId: string | null;
}

export interface DesenhoResponse {
  /** 0 = ainda não há desenho. */
  revisao: number;
  documento: DocumentoDesenho;
  importado: boolean;
  importadoDe: { id: string; codigoQr: number; nome: string } | null;
  atualizadoEm: string | null;
  perfil: PerfilDoDesenho;
  logos: LogosDisponiveis;
  problemas: ProblemaDesenho[];
  /** Só nas duas rotas de importação; `null` se nada foi segmentado. */
  recuperados?: Recuperados | null;
  /** Só nas duas rotas de importação. */
  avisos?: AvisoDeImportacao[];
}

export interface Recuperados {
  textos: number;
  imagens: number;
  linhas: number;
  retangulos: number;
  ignorados: number;
}

export interface AvisoDeImportacao {
  codigo: string;
  mensagem: string;
}

export interface ImagemDoDesenho {
  imagemId: string;
  largura: number;
  altura: number;
  bytes: number;
  /** Usada pelo desenho salvo. */
  referenciada: boolean;
}

export const LIMITE_IMAGEM_BYTES = 5 * 1024 * 1024;

export interface SalvarDesenhoRequest {
  revisao: number;
  documento: DocumentoDesenho;
}

export interface RenderizarDesenhoRequest {
  revisao: number;
  motivo: string;
}

export interface ImportarDesenhoRequest {
  revisao: number;
  /** Padrão do servidor: `true`. */
  recuperarConteudo?: boolean;
}

/** `POST .../desenho/importar-de-arquivo`. */
export interface ImportarDeArquivoRequest {
  /** 0 = não há desenho. */
  revisao: number;
  versaoLayout?: number;
  recuperarConteudo?: boolean;
}

/** Aviso da versão gerada; impede publicar quando `bloqueante` (ou `alinhamento-fraco`). */
export interface AvisoDeLayout {
  codigo: string;
  mensagem: string;
  elementoId?: string | null;
  x?: number | null;
  y?: number | null;
  bloqueante?: boolean;
}
