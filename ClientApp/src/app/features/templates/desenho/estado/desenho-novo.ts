/*
 * O desenho com que um template "Desenhar no sistema" começa (spec, Revisão 2): QR, os quatro
 * campos do aluno e uma estrutura para o alinhamento da leitura (moldura a 10 mm da borda e uma
 * linha abaixo do cabeçalho). Tudo pode ser movido ou apagado.
 */
import { DocumentoDesenho, Elemento } from '../../models/desenho.model';
import { PALETA, elementoNovo, posicaoPadrao } from '../utils/elementos';
import { ALTURA_PAGINA, LARGURA_PAGINA, mmParaPontos } from '../utils/geometria';
import { documentoVazio } from './editor-desenho';

const MARGEM = mmParaPontos(10);
const ESPESSURA = 4;
/** Abaixo do QR e dos campos, acima de onde as flags entram. */
const LINHA_Y = 800;
/** A região padrão do QR (100, 100) ficaria sob a moldura: entra um pouco para dentro. */
const QR = { x: 150, y: 150 };

export function documentoDeDesenhoNovo(): DocumentoDesenho {
  const identificacao: Elemento[] = ['qr', 'nome', 'matricula', 'turma', 'unidade'].map((chave) => {
    const item = PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;
    const { x, y } = chave === 'qr' ? QR : posicaoPadrao(chave);
    const semContexto = {
      qtdQuestoes: 0,
      qtdAlternativas: 0,
      perfil: { flags: [], letrasCodigo: '', porLinha: 5 },
      existentes: [],
    };
    return elementoNovo(item, semContexto, x, y);
  });
  const largura = LARGURA_PAGINA - 2 * MARGEM;
  return {
    ...documentoVazio(),
    elementos: [
      {
        id: 'moldura',
        tipo: 'Retangulo',
        x: MARGEM,
        y: MARGEM,
        largura,
        altura: ALTURA_PAGINA - 2 * MARGEM,
        espessura: ESPESSURA,
        preenchimento: 'nenhum',
      },
      {
        id: 'linha',
        tipo: 'Linha',
        x: MARGEM,
        y: LINHA_Y,
        comprimento: largura,
        orientacao: 'horizontal',
        espessura: ESPESSURA,
      },
      ...identificacao,
    ],
  };
}
