/*
 * "Como o servidor o desenharia", no mock: 1240 px, sem fontes (textos viram barras) e sem
 * canvas. Usa a mesma geometria do editor; o master de verdade é desenhado pelo backend.
 */
import { DocumentoDesenho, PerfilDoDesenho } from '@features/templates/models/desenho.model';
import {
  Caixa,
  bolhasDoElemento,
  caixaDaLinha,
  linhasDoTexto,
  letrasDoCabecalho,
  numerosDaGrade,
  rotulosDeFlags,
} from '@features/templates/desenho/utils/geometria';
import { Tela } from './png.mock';

export function desenharDesenho(
  documento: DocumentoDesenho,
  perfil: PerfilDoDesenho,
  { destacar = false } = {},
): Uint8Array<ArrayBuffer> {
  const tela = new Tela(documento.pagina.largura / 2, documento.pagina.altura / 2);
  const m = (v: number) => v / 2;
  const caixa = (c: Caixa, tom: number) =>
    tela.retangulo(m(c.x), m(c.y), Math.max(1, m(c.largura)), Math.max(1, m(c.altura)), tom);
  const contorno = (c: Caixa, espessura: number, tom: number) => {
    if (espessura <= 0) return;
    caixa({ ...c, altura: espessura }, tom);
    caixa({ ...c, y: c.y + c.altura - espessura, altura: espessura }, tom);
    caixa({ ...c, largura: espessura }, tom);
    caixa({ ...c, x: c.x + c.largura - espessura, largura: espessura }, tom);
  };
  const barra = (c: Caixa) => caixa({ ...c, y: c.y + c.altura * 0.25, altura: c.altura * 0.5 }, 90);
  const { raio, espessura } = documento.bolha;

  for (const e of documento.elementos) {
    switch (e.tipo) {
      case 'Qr':
        // O QR só é impresso nos cartões; a prévia da versão marca a região.
        if (destacar) contorno(e, 8, 120);
        break;
      case 'CampoAluno':
        if (destacar) contorno(e, 4, 150);
        break;
      case 'Retangulo':
        if (e.preenchimento === 'cinza') caixa(e, 128);
        contorno(e, e.espessura, 0);
        break;
      case 'CaixaDeTexto':
        contorno(e, e.espessura, 0);
        linhasDoTexto(e).linhas.forEach((l) => barra(l.caixa));
        break;
      case 'Texto':
        linhasDoTexto(e).linhas.forEach((l) => barra(l.caixa));
        break;
      case 'Linha':
        caixa(caixaDaLinha(e), 0);
        break;
      case 'Logo':
        caixa(e, 190);
        break;
      default:
        for (const b of bolhasDoElemento(e, perfil)) {
          tela.anel(m(b.x), m(b.y), m(raio), Math.max(1, m(espessura)), destacar ? 0 : 40);
        }
        if (e.tipo === 'GradeDeQuestoes') {
          for (const n of numerosDaGrade(e, raio)) {
            tela.numero(Number(n.texto), m(n.caixa.x), m(n.caixa.y), 2);
          }
          letrasDoCabecalho(e, raio).forEach((l) => barra(l.caixa));
        }
        if (e.tipo === 'QuadroDeFlags') {
          rotulosDeFlags(e, raio).forEach((r) =>
            barra({ ...r.caixa, largura: Math.min(r.caixa.largura, r.texto.length * raio) }),
          );
        }
    }
  }
  return tela.png();
}
