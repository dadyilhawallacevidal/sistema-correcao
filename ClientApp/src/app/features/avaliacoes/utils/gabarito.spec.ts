import { interpretarGabarito, resumirGabarito } from './gabarito';

describe('interpretarGabarito', () => {
  it('reads pasted pairs in the usual separators', () => {
    const { itens, erros } = interpretarGabarito('1-A 2-b, 3) C; 4D\n5 = A', 5, 4);
    expect(erros).toEqual([]);
    expect(itens.map((i) => `${i.numero}${i.gabarito}`)).toEqual(['1A', '2B', '3C', '4D', '5A']);
  });

  it('rejects letters and numbers outside the exam, keeping the valid ones', () => {
    const { itens, erros } = interpretarGabarito('1-A 2-E 9-B 1-C xyz', 5, 4);
    expect(itens).toEqual([{ numero: 1, gabarito: 'A' }]);
    expect(erros).toEqual([
      'Questão 2: "E" é inválida: a prova tem 4 respostas.',
      'Questão 9: a prova tem 5 questões.',
      'Questão 1 aparece mais de uma vez.',
      'Trecho não reconhecido: "xyz".',
    ]);
  });

  it('reads CSV with header, quotes, decimal comma and cancelled questions', () => {
    const csv = [
      'numero;gabarito;disciplina;assunto;peso;anulada',
      '1;a;Matemática;"Frações; decimais";1,5;não',
      '2;;Matemática;;2;sim',
      '3;B',
    ].join('\n');
    const { itens, erros } = interpretarGabarito(csv, 3, 4);
    expect(erros).toEqual([]);
    expect(itens).toEqual([
      {
        numero: 1,
        gabarito: 'A',
        disciplina: 'Matemática',
        assunto: 'Frações; decimais',
        peso: 1.5,
        anulada: false,
      },
      { numero: 2, disciplina: 'Matemática', peso: 2, anulada: true },
      { numero: 3, gabarito: 'B' },
    ]);
  });

  it('reports invalid CSV values and reads tab separated columns', () => {
    expect(interpretarGabarito('1;A;LP;;200;talvez', 1, 4).erros).toEqual([
      'Questão 1: peso "200" é inválido (0 a 100).',
      'Questão 1: use "sim" ou "não" para anulada.',
    ]);
    expect(interpretarGabarito('1\tC\tHistória', 1, 4).itens).toEqual([
      { numero: 1, gabarito: 'C', disciplina: 'História' },
    ]);
  });

  it('summarises the answer key', () => {
    const base = { assunto: null, anulada: false };
    expect(
      resumirGabarito([
        { ...base, numero: 1, gabarito: 'A', disciplina: 'LP', peso: 2.5 },
        { ...base, numero: 2, gabarito: null, disciplina: '', peso: 0.5, anulada: true },
      ]),
    ).toEqual({
      total: 2,
      preenchidas: 1,
      anuladas: 1,
      pesoTotal: 3,
      disciplinas: [
        { disciplina: 'LP', questoes: 1 },
        { disciplina: 'Sem disciplina', questoes: 1 },
      ],
    });
  });
});
