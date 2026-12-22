/* Regras de correção do contrato (seção 5), com os exemplos numéricos de 5.5. */
import { QuestaoProvaMock, corrigir, media } from '../../mock/piloto/resultados.mock';

function prova(
  gabarito: string,
  opcoes: { peso?: number[]; anuladas?: number[]; disciplinas?: string[] } = {},
): QuestaoProvaMock[] {
  return [...gabarito].map((letra, i) => ({
    numero: i + 1,
    disciplina: opcoes.disciplinas?.[i] ?? 'Geral',
    gabarito: letra,
    peso: opcoes.peso?.[i] ?? null,
    anulada: opcoes.anuladas?.includes(i + 1) ?? false,
  }));
}

describe('correction rules of the mock', () => {
  const pesos = [2, 2, 2, 2, 2];
  const a = prova('ABCDA', { peso: pesos, anuladas: [5] });

  it('adds the weight of the annulled question whatever was marked (examples A and E)', () => {
    expect(corrigir(a, 'ABC-E')).toMatchObject({
      nota: 8,
      notaMaxima: 10,
      acertos: 3,
      brancos: 1,
      anuladas: 1,
    });
    expect(corrigir(prova('ABCDA', { peso: pesos, anuladas: [4, 5] }), 'ABC-E').nota).toBe(10);
    expect(corrigir(prova('ABCDA', { peso: pesos }), 'ABC-E').nota).toBe(6);
  });

  it('rounds once, half up, without weights (example B)', () => {
    const q44 = prova('A'.repeat(44), { anuladas: [1] });
    expect(corrigir(q44, 'B' + 'A'.repeat(29) + 'B'.repeat(14))).toMatchObject({
      nota: 6.82,
      acertos: 29,
      erros: 14,
    });
    expect(corrigir(prova('A'.repeat(16)), 'A' + 'B'.repeat(15)).nota).toBe(0.63);
  });

  it('classifies blank, erasure and discipline scores (example C)', () => {
    const c = corrigir(
      prova('ABCD', {
        peso: [2.5, 2.5, 3, 2],
        anuladas: [3],
        disciplinas: ['LP', 'LP', 'MA', 'MA'],
      }),
      'A*-D',
    );
    expect(c.questoes.map((q) => q.classe)).toEqual(['Acerto', 'Rasura', 'Anulada', 'Acerto']);
    expect(c.nota).toBe(7.5);
    expect(c.disciplinas.map((d) => [d.disciplina, d.nota])).toEqual([
      ['LP', 5],
      ['MA', 10],
    ]);
  });

  it('leaves flagged, pending and divergent cards without a score (example D)', () => {
    expect(corrigir(a, 'ABC-E', ['transferido'])).toMatchObject({
      situacao: 'NaoCorrigido',
      motivo: 'transferido',
      nota: null,
      acertos: null,
    });
    expect(corrigir(a, 'ABC?E').situacao).toBe('Pendente');
    expect(corrigir(a, 'ABC')).toMatchObject({ situacao: 'Erro', motivo: 'gabaritoDivergente' });
  });

  it('averages only the given scores (example F)', () => {
    expect(media([8, 6.82])).toBe(7.41);
    expect(media([])).toBeNull();
  });
});
