/*
 * Documento do desenho, versão 1 (specs/001-editor-layout-master/contracts/desenho-v1.md), e API do
 * desenho (contracts/api-desenho.md). Unidade: pontos do master (2480 × 3508), sempre inteiros;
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
  | 'CodigoDeficiencia';

export type CampoDoAluno = Exclude<CampoPosicao, 'Qr'>;
export type DonoDoLogo = 'Cliente' | 'Empresa';
export type Alinhamento = 'esquerda' | 'centro' | 'direita';
export type Orientacao = 'horizontal' | 'vertical';
export type Preenchimento = 'nenhum' | 'cinza';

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

export interface ElementoCaixaDeTexto extends ElementoBase {
  tipo: 'CaixaDeTexto';
  largura: number;
  altura: number;
  /** 0 = sem borda. */
  espessura: number;
  texto: string;
  tamanhoFonte: number;
  negrito: boolean;
  alinhamento: Alinhamento;
}

export interface ElementoLinha extends ElementoBase {
  tipo: 'Linha';
  comprimento: number;
  orientacao: Orientacao;
  espessura: number;
}

export interface ElementoTexto extends ElementoBase {
  tipo: 'Texto';
  largura: number;
  altura: number;
  texto: string;
  tamanhoFonte: number;
  negrito: boolean;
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
}

export interface ElementoCodigoDeficiencia extends ElementoBase {
  tipo: 'CodigoDeficiencia';
  passoX: number;
  passoY: number;
  rotulos: boolean;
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
  | ElementoCodigoDeficiencia;

export interface Bolha {
  raio: number;
  espessura: number;
}

export interface DocumentoDesenho {
  versaoEsquema: 1;
  pagina: { largura: number; altura: number };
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
}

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
}

/** Aviso da versão gerada; não impede publicar. */
export interface AvisoDeLayout {
  codigo: string;
  mensagem: string;
  elementoId?: string | null;
  x?: number | null;
  y?: number | null;
}
