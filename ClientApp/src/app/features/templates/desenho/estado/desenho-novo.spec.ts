import { PerfilDoDesenho } from '../../models/desenho.model';
import {
  ALTURA_PAGINA,
  LARGURA_PAGINA,
  caixaDoElemento,
  caixasDeTinta,
  mmParaPontos,
  sobrepoem,
} from '../utils/geometria';
import { documentoDeDesenhoNovo } from './desenho-novo';

const perfil: PerfilDoDesenho = { flags: [], letrasCodigo: '', porLinha: 5 };

describe('documentoDeDesenhoNovo', () => {
  const documento = documentoDeDesenhoNovo();
  const um = (id: string) => documento.elementos.find((e) => e.id === id)!;

  it('starts with the QR, the four student fields, a frame and a line', () => {
    expect(documento.elementos.map((e) => e.id)).toEqual([
      'moldura',
      'linha',
      'qr',
      'nome',
      'matricula',
      'turma',
      'unidade',
    ]);
    expect(documento.elementos.flatMap((e) => (e.tipo === 'CampoAluno' ? [e.campo] : []))).toEqual([
      'Nome',
      'Matricula',
      'Turma',
      'Unidade',
    ]);
    const margem = mmParaPontos(10);
    expect(um('moldura')).toMatchObject({
      tipo: 'Retangulo',
      x: margem,
      y: margem,
      largura: LARGURA_PAGINA - 2 * margem,
      altura: ALTURA_PAGINA - 2 * margem,
      preenchimento: 'nenhum',
    });
    expect(um('linha')).toMatchObject({ tipo: 'Linha', orientacao: 'horizontal', x: margem });
  });

  it('keeps the ink out of the QR region and the line below the header', () => {
    const qr = caixaDoElemento(um('qr'), documento.bolha, perfil);
    const tinta = documento.elementos.flatMap((e) => caixasDeTinta(e, documento.bolha));
    expect(tinta.filter((t) => sobrepoem(t, qr))).toEqual([]);
    for (const e of documento.elementos) {
      if (e.tipo === 'Qr' || e.tipo === 'CampoAluno') {
        expect(e.y + e.altura, e.id).toBeLessThan(um('linha').y);
      }
    }
  });
});
