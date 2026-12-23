/* Perfil efetivo de um template: o da versão do .txt com as quantidades do cadastro. */
import { PerfilDoDesenho } from '@features/templates/models/desenho.model';
import { VersaoTxt } from '@features/templates/models/templates.model';
import { perfilDaVersao } from '@features/templates/utils/perfil';

export { perfilDaVersao };

export function perfilEfetivo(
  versao: VersaoTxt | null,
  qtdFlags: number | null,
  qtdCodigo: number | null,
): PerfilDoDesenho {
  const base = perfilDaVersao(versao) ?? perfilDaVersao('1.2')!;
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
