import { formatarBytes } from './formatar';

export interface LimitesArquivo {
  /** Extensões (`.pdf`) ou tipos MIME (`image/png`, `image/*`). Vazio = qualquer um. */
  aceitos?: string[];
  tamanhoMaximo?: number;
  tamanhoTotalMaximo?: number;
  quantidadeMaxima?: number;
}

export const MB = 1024 * 1024;

export function tipoAceito(arquivo: { name: string; type: string }, aceitos: string[]): boolean {
  if (aceitos.length === 0) return true;
  const nome = arquivo.name.toLowerCase();
  return aceitos.some((a) => {
    const regra = a.toLowerCase();
    if (regra.startsWith('.')) return nome.endsWith(regra);
    if (regra.endsWith('/*')) return arquivo.type.startsWith(regra.slice(0, -1));
    return arquivo.type === regra;
  });
}

/** Só antecipa a resposta: quem decide é o servidor, pelo conteúdo. */
export function filtrarArquivos(
  atuais: File[],
  novos: File[],
  limites: LimitesArquivo,
): { arquivos: File[]; recusas: string[] } {
  const arquivos = [...atuais];
  const recusas: string[] = [];
  let total = arquivos.reduce((soma, a) => soma + a.size, 0);
  for (const arquivo of novos) {
    const recusar = (motivo: string) => recusas.push(`${arquivo.name}: ${motivo}`);
    if (!tipoAceito(arquivo, limites.aceitos ?? [])) {
      recusar('tipo não aceito.');
    } else if (arquivo.size === 0) {
      recusar('arquivo vazio.');
    } else if (limites.tamanhoMaximo && arquivo.size > limites.tamanhoMaximo) {
      recusar(`passa de ${formatarBytes(limites.tamanhoMaximo)}.`);
    } else if (limites.quantidadeMaxima && arquivos.length >= limites.quantidadeMaxima) {
      recusar(`passa do limite de ${limites.quantidadeMaxima} arquivo(s).`);
    } else if (limites.tamanhoTotalMaximo && total + arquivo.size > limites.tamanhoTotalMaximo) {
      recusar(`o total passa de ${formatarBytes(limites.tamanhoTotalMaximo)}.`);
    } else {
      arquivos.push(arquivo);
      total += arquivo.size;
    }
  }
  return { arquivos, recusas };
}
