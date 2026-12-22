import { QuestaoRevisao, marcacoesDoCartao, numeroDaMarcacao } from './leitura.geometria';
import { explicarRegra, resumoContadores, textoPendencias } from './leitura.textos';
import { MarcaBolha } from './models/leitura.model';

const regiao = { x: 1, y: 2, largura: 3, altura: 4 };
const marca = (letra: string, preenchimento: number, extra: Partial<MarcaBolha> = {}) => ({
  letra,
  preenchimento,
  marcada: false,
  duvidosa: false,
  rasura: false,
  foraDaBolha: false,
  regiao,
  ...extra,
});
const questao = (marcas: QuestaoRevisao['marcas'], pendente = false): QuestaoRevisao => ({
  numero: 17,
  classificacao: pendente ? 'Duvidosa' : 'Unica',
  pendente,
  resposta: pendente ? 'Pendente' : 'Letra',
  letra: pendente ? null : 'B',
  sugestao: { resposta: 'Letra', letra: 'B' },
  marcas,
  regiao,
});

describe('reading screen rules', () => {
  it('explains the rule that fired, quoting defaults only without calibration', () => {
    const rasura = questao([
      marca('B', 0.97, { marcada: true }),
      marca('C', 0.8, { rasura: true }),
    ]);
    expect(explicarRegra(rasura, 0).join()).toContain('C tem 82% do preenchimento de B');
    expect(explicarRegra(rasura, 0).join()).toContain('padrão: até 85%');
    expect(explicarRegra(rasura, 2).join()).not.toContain('padrão');

    const duvida = questao([marca('B', 0.58, { duvidosa: true })], true);
    expect(explicarRegra(duvida, 0)[0]).toContain('Marca duvidosa: B com 58%');
    expect(explicarRegra(questao([marca('A', 0.1)]), 0)).toEqual([
      'Nenhuma bolha atingiu o limiar de marcação.',
    ]);
  });

  it('draws the pending question in yellow and the erasure in wine', () => {
    const marcacoes = marcacoesDoCartao(
      [questao([marca('B', 0.97, { marcada: true }), marca('C', 0.8, { rasura: true })], true)],
      null,
    );
    expect(marcacoes.map((m) => [m.id, m.tipo])).toEqual([
      ['q17', 'duvida'],
      ['q17-B', 'info'],
      ['q17-C', 'perigo'],
    ]);
    expect(numeroDaMarcacao('q17-C')).toBe(17);
  });

  it('draws nothing when the contract sends no coordinates', () => {
    const { regiao: _r, ...lida } = marca('B', 0.97, { marcada: true });
    const semRegiao = questao([lida], true);
    delete semRegiao.regiao;
    expect(marcacoesDoCartao([semRegiao], 17)).toEqual([]);
  });

  it('summarizes counts and pending items', () => {
    expect(resumoContadores({ lido: 2, revisado: 1, requerRevisao: 2, erro: 1 })).toBe(
      '3 lidos · 2 em revisão · 1 erro',
    );
    expect(textoPendencias({ questoesPendentes: [3, 8], flagsPendentes: ['ausente'] })).toBe(
      'Questão 3, 8 · Quadro: Ausente',
    );
  });
});
