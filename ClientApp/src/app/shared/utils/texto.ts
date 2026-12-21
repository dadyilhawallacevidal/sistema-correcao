const IGNORADAS = new Set(['de', 'da', 'do', 'das', 'dos', 'e', '-', '·']);

/** Iniciais para avatar/logo sem imagem: "SEMED Manaus" → "SM". */
export function sigla(nome: string | null | undefined): string {
  const palavras = (nome ?? '')
    .split(/\s+/)
    .filter((p) => p && !IGNORADAS.has(p.toLowerCase()));
  if (palavras.length === 0) return '?';
  if (palavras.length === 1) return palavras[0].slice(0, 2).toUpperCase();
  return (palavras[0][0] + palavras[palavras.length - 1][0]).toUpperCase();
}

export function semAcento(texto: string): string {
  return texto.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
}

export function gerarSlug(nome: string): string {
  return semAcento(nome)
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 50);
}

/** Contrato 1.2: string vazia equivale a `null` em campo opcional. */
export function vazioNulo(valor: string | null | undefined): string | null {
  return valor?.trim() || null;
}
