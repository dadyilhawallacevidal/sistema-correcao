/*
 * O contrato (item 55) não devolve a posição das bolhas na imagem alinhada. Os
 * campos `regiao` são uma extensão opcional proposta ao backend: sem eles a
 * imagem aparece normalmente, só sem os retângulos.
 */
import { Marcacao } from '@shared/components/visualizador-imagem';
import { CartaoDetalhe, MarcaBolha, QuestaoCartao } from './models/leitura.model';

/** Pixels da imagem alinhada (espaço do master). */
export interface Regiao {
  x: number;
  y: number;
  largura: number;
  altura: number;
}

export type MarcaRevisao = MarcaBolha & { regiao?: Regiao };
export type QuestaoRevisao = Omit<QuestaoCartao, 'marcas'> & {
  regiao?: Regiao;
  marcas: MarcaRevisao[];
};
export type CartaoRevisao = Omit<CartaoDetalhe, 'questoes'> & { questoes: QuestaoRevisao[] };

export const idQuestao = (numero: number) => `q${numero}`;

/** Número da questão de um id de marcação (`q17` ou `q17-B`). */
export const numeroDaMarcacao = (id: string) => Number(/^q(\d+)/.exec(id)?.[1] ?? 0);

/**
 * Questão pendente em amarelo, rasura e marca fora da bolha em vinho, marcas
 * lidas em azul e a questão selecionada em destaque.
 */
export function marcacoesDoCartao(
  questoes: QuestaoRevisao[],
  selecionada: number | null,
): Marcacao[] {
  return questoes.flatMap((q) => {
    const lista: Marcacao[] = [];
    const atual = q.numero === selecionada;
    if (q.regiao && (q.pendente || atual)) {
      lista.push({
        ...q.regiao,
        id: idQuestao(q.numero),
        tipo: q.pendente ? 'duvida' : 'destaque',
        rotulo: `Questão ${q.numero}${q.pendente ? ' em dúvida' : ''}`,
      });
    }
    for (const m of q.marcas) {
      const tipo =
        m.rasura || m.foraDaBolha
          ? 'perigo'
          : m.duvidosa
            ? 'duvida'
            : m.marcada
              ? 'info'
              : undefined;
      if (!m.regiao || !tipo) continue;
      lista.push({
        ...m.regiao,
        id: `${idQuestao(q.numero)}-${m.letra}`,
        tipo,
        rotulo: `Questão ${q.numero}, ${m.letra}${m.rasura ? ': rasura' : ''}`,
      });
    }
    return lista;
  });
}
