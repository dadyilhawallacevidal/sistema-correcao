/* Importação do gabarito por colagem ou CSV (contrato, item 43: a leitura é feita no Angular). */
import { LETRAS_GABARITO, Letra, ProvaQuestao } from '../models/avaliacoes.model';

export type ItemImportado = Partial<ProvaQuestao> & { numero: number };

export interface ResultadoImportacao {
  itens: ItemImportado[];
  erros: string[];
}

const CABECALHO = /^"?(n[uú]mero|num|quest[aã]o|n[ºo°.]?|q)"?\s*[;,\t]/i;
const LINHA_CSV = /^"?\d+"?\s*[;,\t]/;
const PAR = /(\d+)\s*[-–.):=]?\s*([A-Za-z]+)/g;

export const letrasDe = (qtdAlternativas: number): Letra[] =>
  LETRAS_GABARITO.slice(0, qtdAlternativas);

/**
 * Aceita texto corrido (`1-A 2-B 3-C`) ou CSV com as colunas
 * `numero;gabarito;disciplina;assunto;peso;anulada` (cabeçalho opcional).
 * Entradas inválidas viram mensagem e não são aplicadas.
 */
export function interpretarGabarito(
  texto: string,
  qtdQuestoes: number,
  qtdAlternativas: number,
): ResultadoImportacao {
  const itens = new Map<number, ItemImportado>();
  const erros: string[] = [];
  const letras = letrasDe(qtdAlternativas) as string[];

  const numeroValido = (numero: number): boolean => {
    if (numero < 1 || numero > qtdQuestoes) {
      erros.push(`Questão ${numero}: a prova tem ${qtdQuestoes} questões.`);
      return false;
    }
    if (itens.has(numero)) {
      erros.push(`Questão ${numero} aparece mais de uma vez.`);
      return false;
    }
    return true;
  };
  const letraDe = (numero: number, bruta: string): Letra | null => {
    const letra = bruta.toUpperCase();
    if (letras.includes(letra)) return letra as Letra;
    erros.push(
      `Questão ${numero}: "${bruta}" é inválida: a prova tem ${qtdAlternativas} respostas.`,
    );
    return null;
  };

  const linhas = texto
    .split(/\r?\n/)
    .map((l) => l.trim())
    .filter(Boolean);
  const dados = linhas.length && CABECALHO.test(linhas[0]) ? linhas.slice(1) : linhas;

  if (dados.length && dados.every((l) => LINHA_CSV.test(l))) {
    for (const linha of dados) {
      const separador = linha.includes(';') ? ';' : linha.includes('\t') ? '\t' : ',';
      const [n, gabarito, disciplina, assunto, peso, anulada] = dividir(linha, separador);
      const numero = Number(n);
      if (!numeroValido(numero)) continue;
      const item: ItemImportado = { numero };
      if (gabarito) {
        const letra = letraDe(numero, gabarito);
        if (letra) item.gabarito = letra;
      }
      if (disciplina) item.disciplina = disciplina.slice(0, 60);
      if (assunto) item.assunto = assunto.slice(0, 150);
      if (peso) {
        const valor = Number(separador === ',' ? peso : peso.replace(',', '.'));
        if (Number.isFinite(valor) && valor >= 0 && valor <= 100) item.peso = valor;
        else erros.push(`Questão ${numero}: peso "${peso}" é inválido (0 a 100).`);
      }
      if (anulada) {
        if (/^(s|sim|true|1|x)$/i.test(anulada)) item.anulada = true;
        else if (/^(n|n[aã]o|false|0)$/i.test(anulada)) item.anulada = false;
        else erros.push(`Questão ${numero}: use "sim" ou "não" para anulada.`);
      }
      itens.set(numero, item);
    }
  } else {
    const conteudo = dados.join(' ');
    for (const [, n, bruta] of conteudo.matchAll(PAR)) {
      const numero = Number(n);
      if (!numeroValido(numero)) continue;
      const letra = letraDe(numero, bruta);
      if (letra) itens.set(numero, { numero, gabarito: letra });
    }
    const sobra = conteudo
      .replace(PAR, ' ')
      .replace(/[\s,;|/.\-–]+/g, ' ')
      .trim();
    if (sobra) erros.push(`Trecho não reconhecido: "${sobra.slice(0, 60)}".`);
  }

  return { itens: [...itens.values()].sort((a, b) => a.numero - b.numero), erros };
}

/** Divisão de uma linha CSV, com aspas duplas simples (`"a;b"`, `""` = aspas). */
function dividir(linha: string, separador: string): string[] {
  const campos: string[] = [];
  let atual = '';
  let aspas = false;
  for (let i = 0; i < linha.length; i++) {
    const c = linha[i];
    if (c === '"') {
      if (aspas && linha[i + 1] === '"') atual += linha[++i];
      else aspas = !aspas;
    } else if (c === separador && !aspas) {
      campos.push(atual.trim());
      atual = '';
    } else {
      atual += c;
    }
  }
  campos.push(atual.trim());
  return campos;
}

export interface ResumoGabarito {
  total: number;
  preenchidas: number;
  anuladas: number;
  /** `null` = prova sem pesos. */
  pesoTotal: number | null;
  disciplinas: { disciplina: string; questoes: number }[];
}

export function resumirGabarito(questoes: ProvaQuestao[]): ResumoGabarito {
  const disciplinas = new Map<string, number>();
  for (const q of questoes) {
    const nome = q.disciplina.trim() || 'Sem disciplina';
    disciplinas.set(nome, (disciplinas.get(nome) ?? 0) + 1);
  }
  const pesos = questoes.map((q) => q.peso).filter((p): p is number => p !== null);
  return {
    total: questoes.length,
    preenchidas: questoes.filter((q) => q.gabarito).length,
    anuladas: questoes.filter((q) => q.anulada).length,
    pesoTotal: pesos.length ? Math.round(pesos.reduce((a, b) => a + b, 0) * 1000) / 1000 : null,
    disciplinas: [...disciplinas].map(([disciplina, total]) => ({ disciplina, questoes: total })),
  };
}
