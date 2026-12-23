/* PNG em tons de cinza sem canvas e sem compressão, para as imagens fictícias do mock. */
/* ---------- PNG em tons de cinza, com deflate sem compressão ---------- */

const TABELA_CRC = Array.from({ length: 256 }, (_, n) => {
  let c = n;
  for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});

function crc32(bytes: Uint8Array): number {
  let c = 0xffffffff;
  for (let i = 0; i < bytes.length; i++) c = TABELA_CRC[(c ^ bytes[i]) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

function bloco(tipo: string, dados: Uint8Array): Uint8Array {
  const saida = new Uint8Array(dados.length + 12);
  const visao = new DataView(saida.buffer);
  visao.setUint32(0, dados.length);
  for (let i = 0; i < 4; i++) saida[4 + i] = tipo.charCodeAt(i);
  saida.set(dados, 8);
  visao.setUint32(8 + dados.length, crc32(saida.subarray(4, 8 + dados.length)));
  return saida;
}

function zlibSemCompressao(dados: Uint8Array): Uint8Array {
  const partes = Math.ceil(dados.length / 0xffff);
  const saida = new Uint8Array(dados.length + partes * 5 + 6);
  saida.set([0x78, 0x01]);
  let posicao = 2;
  for (let i = 0; i < partes; i++) {
    const parte = dados.subarray(i * 0xffff, (i + 1) * 0xffff);
    const n = parte.length;
    saida.set([i === partes - 1 ? 1 : 0, n & 0xff, n >> 8, ~n & 0xff, (~n >> 8) & 0xff], posicao);
    saida.set(parte, posicao + 5);
    posicao += 5 + n;
  }
  let a = 1;
  let b = 0;
  for (let i = 0; i < dados.length; i++) {
    a = (a + dados[i]) % 65521;
    b = (b + a) % 65521;
  }
  new DataView(saida.buffer).setUint32(posicao, ((b << 16) | a) >>> 0);
  return saida;
}

export function png(largura: number, altura: number, pixels: Uint8Array): Uint8Array<ArrayBuffer> {
  const linhas = new Uint8Array((largura + 1) * altura);
  for (let y = 0; y < altura; y++) {
    linhas.set(pixels.subarray(y * largura, (y + 1) * largura), y * (largura + 1) + 1);
  }
  const cabecalho = new Uint8Array(13);
  const visao = new DataView(cabecalho.buffer);
  visao.setUint32(0, largura);
  visao.setUint32(4, altura);
  cabecalho.set([8, 0, 0, 0, 0], 8);
  const partes = [
    new Uint8Array([137, 80, 78, 71, 13, 10, 26, 10]),
    bloco('IHDR', cabecalho),
    bloco('IDAT', zlibSemCompressao(linhas)),
    bloco('IEND', new Uint8Array()),
  ];
  const saida = new Uint8Array(partes.reduce((soma, p) => soma + p.length, 0));
  partes.reduce((posicao, p) => {
    saida.set(p, posicao);
    return posicao + p.length;
  }, 0);
  return saida;
}

/* Algarismos 3x5, um bit por ponto, de cima para baixo. */
export const ALGARISMOS = [31599, 11415, 29671, 29647, 23497, 31183, 31215, 29257, 31727, 31695];

/** Imagem em tons de cinza, desenhada a retângulos e anéis. */
export class Tela {
  readonly pixels: Uint8Array;

  constructor(
    readonly largura: number,
    readonly altura: number,
  ) {
    this.pixels = new Uint8Array(largura * altura).fill(255);
  }

  retangulo(x: number, y: number, w: number, h: number, tom: number): void {
    const x0 = Math.max(0, Math.round(x));
    const x1 = Math.min(this.largura, Math.round(x + w));
    for (let j = Math.max(0, Math.round(y)); j < Math.min(this.altura, Math.round(y + h)); j++) {
      if (x1 > x0) this.pixels.fill(tom, j * this.largura + x0, j * this.largura + x1);
    }
  }

  anel(cx: number, cy: number, raio: number, espessura: number, tom: number): void {
    for (let dy = -Math.ceil(raio); dy <= raio; dy++) {
      for (let dx = -Math.ceil(raio); dx <= raio; dx++) {
        const d = Math.hypot(dx, dy);
        if (d <= raio && d > raio - espessura) this.retangulo(cx + dx, cy + dy, 1, 1, tom);
      }
    }
  }

  /** Algarismos 3x5 com pontos de `ponto` pixels; devolve a largura usada. */
  numero(numero: number, x: number, y: number, ponto: number): number {
    const digitos = [...String(numero)];
    digitos.forEach((algarismo, i) => {
      for (let bit = 0; bit < 15; bit++) {
        if ((ALGARISMOS[Number(algarismo)] >> (14 - bit)) & 1) {
          this.retangulo(x + i * 4 * ponto + (bit % 3) * ponto, y + Math.floor(bit / 3) * ponto, ponto, ponto, 0);
        }
      }
    });
    return digitos.length * 4 * ponto;
  }

  png(): Uint8Array<ArrayBuffer> {
    return png(this.largura, this.altura, this.pixels);
  }
}
