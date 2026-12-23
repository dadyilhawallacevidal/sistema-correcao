import { FundoForm, MarcaForm, tipoDeFundo } from './pagina.form';

describe('FundoForm', () => {
  it('has the fields of the chosen kind only', () => {
    expect(new FundoForm('nenhum').campos.map((c) => c.nome)).toEqual(['tipo']);
    expect(new FundoForm('cor').campos.map((c) => c.nome)).toEqual(['tipo', 'cor']);
    expect(new FundoForm('imagem').campos.map((c) => c.nome)).toEqual(['tipo', 'opacidade']);
    expect(tipoDeFundo({ largura: 2480, altura: 3508 })).toBe('nenhum');
  });

  it('writes color and image backgrounds in document units', () => {
    const cor = new FundoForm('cor', { tipo: 'cor', cor: '#eeeeee' });
    cor.controls['cor'].setValue('#FAFAFA');
    expect(cor.fundo()).toEqual({ tipo: 'cor', cor: '#fafafa' });
    cor.controls['cor'].setValue('verde');
    expect(cor.fundo()).toBeUndefined();
    const imagem = new FundoForm('imagem');
    expect(imagem.fundo()).toBeUndefined();
    imagem.controls['opacidade'].setValue(40);
    expect(imagem.fundo('a')).toEqual({ tipo: 'imagem', imagemId: 'a', opacidade: 0.4 });
    imagem.controls['opacidade'].setValue(51);
    expect(imagem.fundo('a')).toBeUndefined();
  });

  it('switches kind with the defaults', () => {
    const form = new FundoForm('nenhum');
    form.controls['tipo'].setValue('cor');
    expect(form.fundo()).toEqual({ tipo: 'cor', cor: '#f5f5f5' });
    form.controls['tipo'].setValue('nenhum');
    expect(form.fundo()).toBeNull();
  });
});

describe('MarcaForm', () => {
  const marca = { imagemId: 'a', opacidade: 0.15, escala: 50, rotacao: 0 };

  it('omits the centre until it is set, and completes the other axis', () => {
    const form = new MarcaForm(marca);
    expect(form.valor()).toEqual(marca);
    form.controls['x'].setValue(10);
    expect(form.valor()?.centro).toEqual({ x: 118, y: 1754 });
  });

  it('refuses values out of range', () => {
    const form = new MarcaForm(marca);
    form.controls['opacidade'].setValue(60);
    expect(form.valor()).toBeUndefined();
  });
});
