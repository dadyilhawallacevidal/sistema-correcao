/* Perfil de flags e código por versão do .txt (data-model.md, `PerfilDeVersao`). */
import { PerfilDoDesenho } from '@features/templates/models/desenho.model';
import { VersaoTxt } from '@features/templates/models/templates.model';

interface PerfilDaVersao {
  flags: string[];
  letras: number;
  porLinha: number;
}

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

/** `null` para `discursivo-1.0` e `questionario-1.0`, que não têm desenho. */
export const perfilDaVersao = (versao: VersaoTxt | null): PerfilDaVersao | null =>
  PERFIS[versao ?? '1.2'] ?? null;

export function perfilEfetivo(
  versao: VersaoTxt | null,
  qtdFlags: number | null,
  qtdCodigo: number | null,
): PerfilDoDesenho {
  const base = perfilDaVersao(versao) ?? PERFIS['1.2']!;
  const flags = Array.from(
    { length: qtdFlags ?? base.flags.length },
    (_, i) => base.flags[i] ?? `flag${i + 1}`,
  );
  return {
    flags,
    letrasCodigo: 'ABCDEFGHIJKL'.slice(0, qtdCodigo ?? base.letras),
    porLinha: base.porLinha,
  };
}
