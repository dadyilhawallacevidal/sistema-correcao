import { Bolha, PerfilDoDesenho } from '../../models/desenho.model';
import { PALETA, elementoNovo } from './elementos';
import { primitivas } from './primitivas';

const bolha: Bolha = { raio: 23, espessura: 3 };
const perfil: PerfilDoDesenho = { flags: ['ausente'], letrasCodigo: 'ABCDE', porLinha: 5 };
const item = (chave: string) => PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;
const novo = (chave: string) =>
  elementoNovo(item(chave), { qtdQuestoes: 4, qtdAlternativas: 4, perfil, existentes: [] }, 500, 500);

describe('primitivas', () => {
  it('draws every element of the palette', () => {
    for (const { chave } of PALETA.flatMap((g) => g.itens)) {
      const p = primitivas(novo(chave), bolha, perfil);
      expect(p.retangulos.length + p.circulos.length + p.textos.length, chave).toBeGreaterThan(0);
    }
  });

  it('draws bubbles, numbers and header letters of a grid', () => {
    const p = primitivas(novo('grade'), bolha, perfil);
    expect(p.circulos).toHaveLength(16);
    expect(p.textos.map((t) => t.texto)).toEqual(['1', '2', '3', '4', 'A', 'B', 'C', 'D']);
  });

  it('writes the letter inside the bubbles of the code', () => {
    const p = primitivas(novo('codigo'), bolha, perfil);
    expect(p.textos.filter((t) => t.classe === 'na-bolha').map((t) => t.texto)).toEqual([
      'A', 'B', 'C', 'D', 'E',
    ]);
  });

  it('keeps the QR and the student fields as regions, without ink', () => {
    for (const chave of ['qr', 'nome']) {
      const p = primitivas(novo(chave), bolha, perfil);
      expect(p.retangulos.map((r) => r.classe)).toEqual(['regiao']);
      expect(p.textos.every((t) => t.classe === 'guia')).toBe(true);
    }
  });

  it('draws the gray numbering background and the colors of a grid', () => {
    const e = {
      ...novo('grade'),
      fundoNumeracao: 'cinza' as const,
      corBolha: '#1f4e9c',
      corNumeracao: '#b01020',
    };
    const p = primitivas(e, bolha, perfil);
    const [fundo, ...outros] = p.retangulos;
    expect(outros).toHaveLength(0);
    expect(fundo.classe).toBe('fundo-numeracao');
    // Termina a 1,2 raio do centro da primeira bolha, com meio passo acima da primeira linha.
    expect(fundo.x + fundo.largura).toBeCloseTo(e.x - 1.2 * bolha.raio);
    expect(fundo.y).toBe(e.y - 42.5);
    expect(fundo.altura).toBe(4 * 85);
    expect(p.circulos.every((c) => c.cor === '#1f4e9c')).toBe(true);
    expect(p.textos.filter((t) => t.cor === '#b01020').map((t) => t.texto)).toEqual([
      '1',
      '2',
      '3',
      '4',
    ]);
  });

  it('keeps black bubbles and no background by default', () => {
    const p = primitivas(novo('grade'), bolha, perfil);
    expect(p.retangulos).toHaveLength(0);
    expect(p.circulos.some((c) => c.cor)).toBe(false);
  });

  it('writes the user text in its family, style and color', () => {
    const e = {
      ...novo('texto'),
      familia: 'Liberation Mono' as const,
      italico: true,
      sublinhado: true,
    };
    const [t] = primitivas({ ...e, cor: '#ff0000' } as typeof e, bolha, perfil).textos;
    expect(t).toMatchObject({
      familia: "'SC Liberation Mono', 'Liberation Mono'",
      italico: true,
      sublinhado: true,
      cor: '#ff0000',
      negrito: true,
    });
  });
});
