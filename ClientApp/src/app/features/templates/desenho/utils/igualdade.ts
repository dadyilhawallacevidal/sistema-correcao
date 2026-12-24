/**
 * Mesmo conteúdo, qualquer que seja a ordem das chaves; chave com `undefined` conta como ausente.
 * Serve ao histórico: o servidor, o formulário e o estado montam o mesmo objeto em ordens diferentes.
 */
export function iguais(a: unknown, b: unknown): boolean {
  if (a === b) return true;
  if (typeof a !== 'object' || typeof b !== 'object' || !a || !b) return false;
  if (Array.isArray(a) !== Array.isArray(b)) return false;
  const x = a as Record<string, unknown>;
  const y = b as Record<string, unknown>;
  return [...new Set([...Object.keys(x), ...Object.keys(y)])].every((k) => iguais(x[k], y[k]));
}
