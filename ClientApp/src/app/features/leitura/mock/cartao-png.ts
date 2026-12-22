/*
 * Desenho do cartão fictício para o modo mock e os testes: PNG indexado sem
 * compressão, gerado sem `canvas` (que o jsdom não tem). Nenhum código de
 * produção importa este arquivo.
 */
import { Regiao } from '../leitura.geometria';

export const LARGURA = 1000;
export const ALTURA = 1414;
export const QUESTOES = 44;
export const LETRAS = ['A', 'B', 'C', 'D'];
export const FLAGS = ['ausente', 'deficiente', 'abandono', 'transferido'];
const RAIO = 14;

export interface Tela {
  largura: number;
  altura: number;
  pixels: Uint8Array;
}

/* Índices da paleta. */
const BRANCO = 0;
const TINTA = 1;
const TRACO = 2;
const CLARO = 3;
const VINHO = 4;
const FUNDO = 5;
const PALETA = [
  255, 255, 255, 27, 41, 66, 110, 116, 130, 225, 230, 239, 138, 43, 69, 244, 245, 248,
];

const centro = (numero: number, indice: number) => {
  const coluna = numero > QUESTOES / 2 ? 1 : 0;
  const x0 = coluna ? 540 : 90;
  return { x0, x: x0 + 90 + indice * 62, y: 430 + ((numero - 1) % (QUESTOES / 2)) * 42 };
};

export function regiaoQuestao(numero: number): Regiao {
  const { x0, y } = centro(numero, 0);
  return { x: x0 - 10, y: y - 20, largura: 310, altura: 40 };
}

export function regiaoBolha(numero: number, letra: string): Regiao {
  const { x, y } = centro(numero, LETRAS.indexOf(letra));
  return { x: x - 18, y: y - 18, largura: 36, altura: 36 };
}

function retangulo(t: Tela, r: Regiao, cor: number): void {
  const x1 = Math.max(0, r.x);
  const x2 = Math.min(t.largura, r.x + r.largura);
  for (let y = Math.max(0, r.y); y < Math.min(t.altura, r.y + r.altura); y++) {
    if (x2 > x1) t.pixels.fill(cor, y * t.largura + x1, y * t.largura + x2);
  }
}

/** Anel do contorno e preenchimento proporcional; `riscada` hachura de vinho. */
function bolha(t: Tela, cx: number, cy: number, preenchimento: number, riscada = false): void {
  const cheio = RAIO * Math.sqrt(Math.max(0, preenchimento));
  for (let dy = -RAIO; dy <= RAIO; dy++) {
    for (let dx = -RAIO; dx <= RAIO; dx++) {
      const d = Math.hypot(dx, dy);
      if (d > RAIO) continue;
      let cor = d > RAIO - 2 ? TRACO : d <= cheio ? TINTA : BRANCO;
      if (riscada && ((dx + dy + 200) % 6 < 2)) cor = VINHO;
      t.pixels[(cy + dy) * t.largura + cx + dx] = cor;
    }
  }
}

/* Letras e algarismos 3×5. */
const GLIFOS: Record<string, string> = {
  '0': '111101101101111',
  '1': '010110010010111',
  '2': '111001111100111',
  '3': '111001111001111',
  '4': '101101111001001',
  '5': '111100111001111',
  '6': '111100111101111',
  '7': '111001001001001',
  '8': '111101111101111',
  '9': '111101111001111',
  A: '010101111101101',
  B: '110101110101110',
  C: '111100100100111',
  D: '110101101101110',
};

function escrever(t: Tela, texto: string, x: number, y: number, escala = 4): void {
  [...texto].forEach((caractere, i) => {
    [...(GLIFOS[caractere] ?? '')].forEach((ponto, p) => {
      if (ponto !== '1') return;
      const px = x + i * 4 * escala + (p % 3) * escala;
      const py = y + Math.floor(p / 3) * escala;
      retangulo(t, { x: px, y: py, largura: escala, altura: escala }, TINTA);
    });
  });
}

export interface Desenho {
  numero: number;
  temQr: boolean;
  bolha(questao: number, letra: string): { preenchimento: number; rasura: boolean };
  flag(nome: string): number;
}

export function desenharCartao(d: Desenho): Tela {
  const t: Tela = { largura: LARGURA, altura: ALTURA, pixels: new Uint8Array(LARGURA * ALTURA) };
  // Âncoras dos cantos.
  for (const x of [20, LARGURA - 55])
    for (const y of [20, ALTURA - 55]) retangulo(t, { x, y, largura: 35, altura: 35 }, TINTA);
  // "QR": blocos pseudoaleatórios; ilegível vira um borrão.
  for (let i = 0; i < 12; i++) {
    for (let j = 0; j < 12; j++) {
      const escuro = d.temQr ? (i * 7 + j * 5 + d.numero) % 3 === 0 : (i + j) % 2 === 0;
      const lado = d.temQr ? 14 : 9;
      if (escuro)
        retangulo(t, { x: 80 + i * 14, y: 70 + j * 14, largura: lado, altura: lado }, TINTA);
    }
  }
  // Cabeçalho e número do cartão.
  for (let i = 0; i < 3; i++)
    retangulo(t, { x: 300, y: 90 + i * 45, largura: 600 - i * 120, altura: 18 }, CLARO);
  escrever(t, String(d.numero), 300, 220, 6);
  // Quadro do aplicador.
  retangulo(t, { x: 80, y: 290, largura: 840, altura: 2 }, TRACO);
  retangulo(t, { x: 80, y: 375, largura: 840, altura: 2 }, TRACO);
  FLAGS.forEach((nome, i) => {
    bolha(t, 120 + i * 210, 335, d.flag(nome));
    retangulo(t, { x: 148 + i * 210, y: 328, largura: 100, altura: 14 }, CLARO);
  });
  for (let numero = 1; numero <= QUESTOES; numero++) {
    const { x0, y } = centro(numero, 0);
    if (numero % 2 === 0) retangulo(t, regiaoQuestao(numero), FUNDO);
    escrever(t, String(numero).padStart(2, '0'), x0, y - 10);
    LETRAS.forEach((letra, i) => {
      const { x } = centro(numero, i);
      const estado = d.bolha(numero, letra);
      bolha(t, x, y, estado.preenchimento, estado.rasura);
      escrever(t, letra, x + 18, y - 7, 3);
    });
  }
  return t;
}

/** Recorte com `margem`, ampliado `escala` vezes (item 57). */
export function recortar(t: Tela, r: Regiao, margem = 2 * RAIO, escala = 2): Tela {
  const x0 = Math.max(0, r.x - margem);
  const y0 = Math.max(0, r.y - margem);
  const largura = Math.min(t.largura - x0, r.largura + 2 * margem) * escala;
  const altura = Math.min(t.altura - y0, r.altura + 2 * margem) * escala;
  const pixels = new Uint8Array(largura * altura);
  for (let y = 0; y < altura; y++) {
    for (let x = 0; x < largura; x++) {
      pixels[y * largura + x] =
        t.pixels[(y0 + Math.floor(y / escala)) * t.largura + x0 + Math.floor(x / escala)];
    }
  }
  return { largura, altura, pixels };
}

/** Imagem "original": a página torta no vidro do scanner. */
export function desalinhar(t: Tela): Tela {
  const pixels = new Uint8Array(t.pixels.length).fill(CLARO);
  for (let y = 0; y < t.altura; y++) {
    const deslocamento = 18 + Math.floor(y / 60);
    pixels.set(
      t.pixels.subarray(y * t.largura, (y + 1) * t.largura - deslocamento),
      y * t.largura + deslocamento,
    );
  }
  return { ...t, pixels };
}

const TABELA_CRC = Array.from({ length: 256 }, (_, n) => {
  let c = n;
  for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});

function crc32(dados: Uint8Array): number {
  let c = 0xffffffff;
  for (const byte of dados) c = TABELA_CRC[(c ^ byte) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

function adler32(dados: Uint8Array): number {
  let a = 1;
  let b = 0;
  for (const byte of dados) {
    a = (a + byte) % 65521;
    b = (b + a) % 65521;
  }
  return ((b << 16) | a) >>> 0;
}

const octetos = (n: number) => [n >>> 24, (n >>> 16) & 0xff, (n >>> 8) & 0xff, n & 0xff];

function bloco(tipo: string, dados: Uint8Array): Uint8Array {
  const saida = new Uint8Array(12 + dados.length);
  saida.set(octetos(dados.length), 0);
  saida.set(
    [...tipo].map((c) => c.charCodeAt(0)),
    4,
  );
  saida.set(dados, 8);
  saida.set(octetos(crc32(saida.subarray(4, 8 + dados.length))), 8 + dados.length);
  return saida;
}

/** zlib com blocos "stored" (sem compressão). */
function zlib(dados: Uint8Array): Uint8Array {
  const MAXIMO = 65535;
  const blocos = Math.ceil(dados.length / MAXIMO);
  const saida = new Uint8Array(2 + dados.length + blocos * 5 + 4);
  saida.set([0x78, 0x01]);
  let p = 2;
  for (let i = 0; i < dados.length; i += MAXIMO) {
    const parte = dados.subarray(i, i + MAXIMO);
    const tamanho = parte.length;
    saida.set(
      [
        i + MAXIMO >= dados.length ? 1 : 0,
        tamanho & 0xff,
        tamanho >>> 8,
        ~tamanho & 0xff,
        (~tamanho >>> 8) & 0xff,
      ],
      p,
    );
    saida.set(parte, p + 5);
    p += 5 + tamanho;
  }
  saida.set(octetos(adler32(dados)), p);
  return saida;
}

export function png(t: Tela): Uint8Array<ArrayBuffer> {
  // Cada linha começa com o byte de filtro (0 = nenhum).
  const linhas = new Uint8Array((t.largura + 1) * t.altura);
  for (let y = 0; y < t.altura; y++) {
    linhas.set(t.pixels.subarray(y * t.largura, (y + 1) * t.largura), y * (t.largura + 1) + 1);
  }
  const partes = [
    new Uint8Array([137, 80, 78, 71, 13, 10, 26, 10]),
    bloco('IHDR', new Uint8Array([...octetos(t.largura), ...octetos(t.altura), 8, 3, 0, 0, 0])),
    bloco('PLTE', new Uint8Array(PALETA)),
    bloco('IDAT', zlib(linhas)),
    bloco('IEND', new Uint8Array(0)),
  ];
  const saida = new Uint8Array(partes.reduce((total, p) => total + p.length, 0));
  let p = 0;
  for (const parte of partes) {
    saida.set(parte, p);
    p += parte.length;
  }
  return saida;
}
