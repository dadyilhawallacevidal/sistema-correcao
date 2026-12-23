/*
 * Imagens do template no mock (specs/002-editor-estilo-fundo-importacao/contracts/api-desenho-v2.md):
 * conferência por assinatura, tamanho, lado e quantidade, e um PNG de mentira para quem não tem
 * o conteúdo guardado.
 */
import { LIMITE_IMAGEM_BYTES } from '@features/templates/models/desenho.model';
import { MockErro, invalido } from '../mock-erro';
import { ArquivoEnviadoMock, novoId } from './apoio-mock';
import { Tela } from './png.mock';

export interface ImagemMock {
  imagemId: string;
  largura: number;
  altura: number;
  bytes: number;
  /** Recorte criado por uma importação: sai quando o desenho que o usa é substituído. */
  recuperada: boolean;
  dataUrl?: string;
}

export const LIMITE_DE_IMAGENS = 20;
const LADO_DE_ENVIO = 4000;
const LADO_GUARDADO = 2480;
/** Acima disto o conteúdo não é guardado, para caber no `localStorage`. */
const LIMITE_NO_NAVEGADOR = 512 * 1024;

const bytesDe = (dataUrl: string): Uint8Array =>
  Uint8Array.from(atob(dataUrl.slice(dataUrl.indexOf(',') + 1)), (c) => c.charCodeAt(0));

function dimensoesDoPng(b: Uint8Array): [number, number] | null {
  if (b.length < 24) return null;
  const visao = new DataView(b.buffer);
  return [visao.getUint32(16), visao.getUint32(20)];
}

/** Lê o primeiro marcador SOF. */
function dimensoesDoJpeg(b: Uint8Array): [number, number] | null {
  const visao = new DataView(b.buffer);
  let i = 2;
  while (i + 9 < b.length && b[i] === 0xff) {
    const marcador = b[i + 1];
    if (marcador >= 0xc0 && marcador <= 0xcf && ![0xc4, 0xc8, 0xcc].includes(marcador)) {
      return [visao.getUint16(i + 7), visao.getUint16(i + 5)];
    }
    i += 2 + visao.getUint16(i + 2);
  }
  return null;
}

/** Confere o arquivo na ordem do servidor e devolve a imagem pronta para guardar. */
export function receberImagem(arquivo: ArquivoEnviadoMock | undefined, total: number): ImagemMock {
  if (!arquivo) throw invalido({ arquivo: ['Envie a imagem.'] });
  if (arquivo.tamanho > LIMITE_IMAGEM_BYTES) {
    throw new MockErro(413, 'arquivo-grande', 'A imagem passa de 5 MB.');
  }
  const b = bytesDe(arquivo.dataUrl);
  const png = b[0] === 0x89 && b[1] === 0x50 && b[2] === 0x4e && b[3] === 0x47;
  const jpeg = b[0] === 0xff && b[1] === 0xd8 && b[2] === 0xff;
  if (!png && !jpeg) {
    throw new MockErro(415, 'tipo-nao-suportado', 'Envie uma imagem PNG ou JPEG.');
  }
  const dimensoes = png ? dimensoesDoPng(b) : dimensoesDoJpeg(b);
  if (!dimensoes || dimensoes.some((lado) => lado < 1 || lado > LADO_DE_ENVIO)) {
    throw invalido({ arquivo: ['A imagem deve ter lados de 1 a 4000 px.'] });
  }
  if (total >= LIMITE_DE_IMAGENS) {
    throw new MockErro(
      400,
      'limite-imagens',
      'O template já tem 20 imagens: apague as não usadas.',
    );
  }
  const fator = Math.min(1, LADO_GUARDADO / Math.max(...dimensoes));
  const [largura, altura] = dimensoes.map((lado) => Math.max(1, Math.round(lado * fator)));
  return {
    imagemId: novoId(),
    largura,
    altura,
    bytes: arquivo.tamanho,
    recuperada: false,
    dataUrl: arquivo.tamanho <= LIMITE_NO_NAVEGADOR ? arquivo.dataUrl : undefined,
  };
}

/** Recorte fictício de uma importação. */
export const recorteRecuperado = (largura: number, altura: number): ImagemMock => ({
  imagemId: novoId(),
  largura,
  altura,
  bytes: largura * altura,
  recuperada: true,
});

export function conteudoDaImagem(imagem: ImagemMock): { conteudo: BlobPart; tipo: string } {
  if (imagem.dataUrl) {
    const tipo = imagem.dataUrl.slice(5, imagem.dataUrl.indexOf(';')) || 'image/png';
    return { conteudo: bytesDe(imagem.dataUrl) as Uint8Array<ArrayBuffer>, tipo };
  }
  const fator = Math.min(1, 200 / Math.max(imagem.largura, imagem.altura));
  const tela = new Tela(
    Math.max(1, Math.round(imagem.largura * fator)),
    Math.max(1, Math.round(imagem.altura * fator)),
  );
  tela.retangulo(0, 0, tela.largura, tela.altura, 190);
  tela.retangulo(tela.largura / 4, tela.altura / 4, tela.largura / 2, tela.altura / 2, 110);
  return { conteudo: tela.png(), tipo: 'image/png' };
}
