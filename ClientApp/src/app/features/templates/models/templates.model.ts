/* Contrato do piloto: seções 1.2, 2.5 e 3.2 (itens 18 a 35). */
import { SituacaoLayout, SituacaoTemplate } from '@shared/models/estados.model';
import { JobAceito } from '@shared/models/job.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { TemplateRef } from '@shared/models/referencias.model';
import { AvisoDeLayout } from './desenho.model';

export type { SituacaoLayout, SituacaoTemplate };

export type TipoTemplate = 'Prova' | 'Qse' | 'Discursivo';

export type VersaoTxt =
  '1.0' | '1.1' | '1.2' | '1.3' | '1.4' | 'discursivo-1.0' | 'questionario-1.0';
export const VERSOES_TXT: VersaoTxt[] = [
  '1.0',
  '1.1',
  '1.2',
  '1.3',
  '1.4',
  'discursivo-1.0',
  'questionario-1.0',
];

export type OrigemMaster = 'Arquivo' | 'Desenho';

/** Campos do editor de layout em `GET /templates` e `GET /templates/{id}`. */
export interface CartaoDoTemplate {
  origemMaster: OrigemMaster;
  temDesenho: boolean;
  /** Sem valor = padrão da versão do .txt. */
  qtdFlags: number | null;
  qtdCodigoDeficiencia: number | null;
}

/** Linha de `GET /templates`. */
export interface Template extends TemplateRef, CartaoDoTemplate {
  tipo: TipoTemplate;
  versaoTxt: VersaoTxt | null;
  temMaster: boolean;
  versaoLayoutPublicada: number | null;
  criadoEm: string;
  atualizadoEm: string;
}

export type CampoPosicao = 'Qr' | 'Nome' | 'Matricula' | 'Turma' | 'Unidade';

export interface Posicao {
  campo: CampoPosicao;
  /** Pixels do master normalizado (2480 px de largura). */
  x: number;
  y: number;
  largura: number;
  altura: number;
  /** 6 a 24 pt; o `Qr` não tem. */
  tamanhoFonte?: number | null;
}

/** `GET /templates/{id}`. */
export interface TemplateDetalhe extends TemplateRef, CartaoDoTemplate {
  tipo: TipoTemplate;
  versaoTxt: VersaoTxt | null;
  temMaster: boolean;
  emUso: boolean;
  layoutPublicado: { id: string; versao: number } | null;
  calibracaoVersao: number;
  /** Sempre as cinco posições. */
  posicoes: Posicao[];
  criadoEm: string;
  atualizadoEm: string;
}

export interface TemplatePayload {
  tipo: TipoTemplate;
  codigoQr: number;
  nome: string;
  qtdQuestoes: number;
  qtdAlternativas: number;
  versaoTxt?: VersaoTxt | null;
  /** Omitido no `POST` = `Arquivo`; no `PUT` = mantém. */
  origemMaster?: OrigemMaster;
  /** 0..8. */
  qtdFlags?: number | null;
  /** 0..12, múltiplo do número por linha da versão. */
  qtdCodigoDeficiencia?: number | null;
}

export interface FiltroTemplates extends ParametrosListagem {
  tipo?: TipoTemplate;
  situacao?: SituacaoTemplate;
  qtdAlternativas?: number;
  qtdQuestoes?: number;
  /** `codigoQr` ou `nome`; `-` = decrescente. */
  ordenar?: string;
}

export const LIMITE_MASTER_BYTES = 20 * 1024 * 1024;

/** `PUT /templates/{id}/master` (parte `arquivo`, PNG). */
export interface MasterEnviado {
  temMaster: boolean;
  largura: number;
  altura: number;
}

/* ---------- layout ---------- */

export type OrigemLayout = 'Extracao' | 'CargaInicial' | 'Desenho';

export interface Regiao {
  x: number;
  y: number;
  largura: number;
  altura: number;
}

export interface ExtrairLayoutRequest {
  motivo: string;
  parametros?: {
    qr?: Regiao;
    minimoAlternativas?: number;
    minimoLinhasPorColuna?: number;
  };
}

export interface ExtrairLayoutAceito extends JobAceito {
  layoutId: string;
  versao: number;
}

/** Item de `GET /templates/{id}/layouts` (sem paginação, versão decrescente). */
export interface LayoutResumo {
  id: string;
  versao: number;
  situacao: SituacaoLayout;
  origem: OrigemLayout;
  consistente: boolean;
  motivo: string;
  criadoEm: string;
  /** Códigos dos avisos que impedem publicar esta versão. */
  bloqueios: string[];
}

/** `GET /templates/{id}/layouts/{versao}`. */
export interface LayoutDetalhe {
  id: string;
  versao: number;
  situacao: SituacaoLayout;
  origem: OrigemLayout;
  motivo: string;
  largura: number;
  altura: number;
  qtdQuestoes: number;
  qtdAlternativas: number;
  qtdFlags: number;
  qtdCodigoDeficiencia: number;
  circulosIgnorados: number;
  consistente: boolean;
  divergencias: string[];
  qr: Regiao;
  publicadoEm: string | null;
  avisos: AvisoDeLayout[];
  importado: boolean;
  /** As da versão desenhada; `null` nas demais. */
  posicoes: Posicao[] | null;
}

/** Largura, em pixels, do PNG de `.../previa`. */
export const LARGURA_PREVIA = 1240;

/* ---------- calibração, posições, ciclo ---------- */

export interface CalibracaoValores {
  limiarMarcada: number | null;
  limiarDuvidoso: number | null;
  razaoRasura: number | null;
  nivelTintaSolida: number | null;
  detectarMarcaForaDaBolha: boolean | null;
}

export interface Calibracao {
  /** 0 = só padrões. */
  versao: number;
  /** Objeto completo, com `null` onde vale o padrão. */
  valores: CalibracaoValores;
  efetivos: {
    limiarMarcada: number;
    limiarDuvidoso: number;
    razaoRasura: number;
    nivelTintaSolida: number;
    detectarMarcaForaDaBolha: boolean;
  };
}

export interface PosicoesPayload {
  posicoes: Posicao[];
}

export type ConjuntoCargaInicial = 'semed-manaus' | 'seduc-pa' | 'saquarema' | 'boavista' | 'sjm';

export interface CargaInicialRequest {
  /** Padrão = `slug` do cliente. */
  conjunto?: ConjuntoCargaInicial;
}

export interface CargaInicialResposta {
  criados: number;
  ignorados: number;
  semMaster: number[];
}
