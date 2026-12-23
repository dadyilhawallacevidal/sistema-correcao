import { Elemento, PerfilDoDesenho } from '../../models/desenho.model';
import { PALETA, elementoNovo } from '../utils/elementos';
import { mmParaPontos } from '../utils/geometria';
import { CartaoForm, QuadroDeFlagsForm, formularioDoElemento } from './propriedades.form';

const perfil: PerfilDoDesenho = {
  flags: ['ausente', 'deficiente', 'abandono'],
  letrasCodigo: 'ABCDE',
  porLinha: 5,
};
const item = (chave: string) => PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;
const novo = (chave: string, x = 307, y = 1594): Elemento =>
  elementoNovo(item(chave), { qtdQuestoes: 40, qtdAlternativas: 4, perfil, existentes: [] }, x, y);

describe('propriedades forms', () => {
  it('keeps every property of every type unchanged when nothing is edited', () => {
    for (const { chave } of PALETA.flatMap((g) => g.itens)) {
      const e = novo(chave);
      const form = formularioDoElemento(e, perfil);
      expect(form.valid, chave).toBe(true);
      // Só `quantidade` pode vir como `undefined`, e é omitida do documento.
      expect(JSON.parse(JSON.stringify({ ...e, ...form.alteracoes() })), chave).toEqual(e);
    }
  });

  it('shows millimetres and writes integer points', () => {
    const form = formularioDoElemento(novo('qr', 118, 0), perfil);
    expect(form.controls['x'].value).toBe(9.99);
    form.controls['x'].setValue(20);
    form.controls['largura'].setValue(30.5);
    expect(form.alteracoes()).toMatchObject({
      x: mmParaPontos(20),
      y: 0,
      largura: mmParaPontos(30.5),
      altura: 540,
    });
  });

  it('enforces the limits of the contract', () => {
    const qr = formularioDoElemento(novo('qr'), perfil);
    qr.controls['largura'].setValue(25);
    expect(qr.controls['largura'].valid).toBe(false);
    qr.controls['largura'].setValue(25.4);
    expect(qr.controls['largura'].valid).toBe(true);

    const grade = formularioDoElemento(novo('grade'), perfil);
    grade.controls['alternativas'].setValue(11);
    grade.controls['colunas'].setValue(1.5);
    expect(grade.controls['alternativas'].valid).toBe(false);
    expect(grade.controls['colunas'].valid).toBe(false);
  });

  it('adds and removes flag items with the next free name of the profile', () => {
    const quadro = { ...novo('flags'), itens: [{ nome: 'ausente', rotulo: 'Faltou' }] } as Elemento;
    const form = formularioDoElemento(quadro, perfil) as QuadroDeFlagsForm;
    expect(form.podeRemover).toBe(false);
    form.incluir(['deficiente']);
    expect(form.alteracoes()['itens']).toEqual([
      { nome: 'ausente', rotulo: 'Faltou' },
      { nome: 'abandono', rotulo: 'Abandono' },
    ]);
    form.remover(0);
    expect(form.itens.length).toBe(1);
  });

  it('checks radius and stroke of the bubbles together', () => {
    const form = new CartaoForm({ raio: 23, espessura: 3 });
    expect(form.valid).toBe(true);
    expect(form.alteracoes()).toEqual({ raio: 23, espessura: 3 });
    form.patchValue({ espessura: 1 });
    expect(form.errors).toEqual({ razaoDoTraco: true });
    form.patchValue({ raio: 4, espessura: 0.25 });
    expect(form.controls['raio'].valid).toBe(false);
  });
});
