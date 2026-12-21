export const COR_REGEX = /^#[0-9a-fA-F]{6}$/;

function canais(cor: string): [number, number, number] {
  return [1, 3, 5].map((i) => parseInt(cor.slice(i, i + 2), 16)) as [number, number, number];
}

function luminancia(cor: string): number {
  const [r, g, b] = canais(cor).map((v) => {
    const c = v / 255;
    return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** Razão de contraste WCAG entre duas cores `#RRGGBB`. */
export function contraste(a: string, b: string): number {
  const [claro, escuro] = [luminancia(a), luminancia(b)].sort((x, y) => y - x);
  return (claro + 0.05) / (escuro + 0.05);
}

/** Mistura `cor` com `outra`; `peso` é a fração de `cor` que permanece. */
export function misturar(cor: string, outra: string, peso: number): string {
  const a = canais(cor);
  const b = canais(outra);
  return (
    '#' +
    a.map((v, i) => Math.round(v * peso + b[i] * (1 - peso)).toString(16).padStart(2, '0')).join('')
  );
}
