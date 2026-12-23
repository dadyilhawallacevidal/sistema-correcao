/* Flags e código de deficiência por versão do .txt (data-model.md, `PerfilDeVersao`). */
import { VersaoTxt } from '../models/templates.model';

export interface PerfilDaVersao {
  flags: string[];
  letras: number;
  porLinha: number;
}

/** Faixas de `qtdFlags` e `qtdCodigoDeficiencia` (api-desenho.md). */
export const FLAGS_MAXIMO = 8;
export const CODIGO_MAXIMO = 12;

const FLAGS_12 = ['ausente', 'deficiente', 'abandono', 'transferido'];

const PERFIS: Partial<Record<VersaoTxt, PerfilDaVersao>> = {
  '1.0': {
    flags: ['ausente', 'presenteNaoRespondeu', 'respondeuNaoCartao', 'professorTransferido'],
    letras: 0,
    porLinha: 5,
  },
  '1.1': { flags: ['ausente', 'presenteNaoRespondeu'], letras: 0, porLinha: 5 },
  '1.2': { flags: FLAGS_12, letras: 10, porLinha: 5 },
  '1.3': { flags: FLAGS_12, letras: 12, porLinha: 6 },
  '1.4': {
    flags: ['ausente', 'laudadoNaoRealizou', 'laudadoRealizou', 'transferido'],
    letras: 0,
    porLinha: 5,
  },
};

/** `null` (sem versão) vale 1.2; `discursivo-1.0` e `questionario-1.0` não têm desenho: `null`. */
export const perfilDaVersao = (versao: VersaoTxt | null): PerfilDaVersao | null =>
  PERFIS[versao ?? '1.2'] ?? null;
