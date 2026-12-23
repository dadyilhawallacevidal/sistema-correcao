import { TemplateDetalhe } from '../models/templates.model';
import { CalibracaoForm } from './calibracao.form';
import { CargaInicialForm } from './carga-inicial.form';
import { ExtracaoForm } from './extracao.form';
import { TemplateForm } from './template.form';

const detalhe: TemplateDetalhe = {
  id: 'm1',
  tipo: 'Prova',
  codigoQr: 34,
  nome: 'Objetiva 44',
  qtdQuestoes: 44,
  qtdAlternativas: 4,
  versaoTxt: '1.2',
  situacao: 'Rascunho',
  temMaster: false,
  emUso: false,
  layoutPublicado: null,
  calibracaoVersao: 0,
  posicoes: [],
  origemMaster: 'Arquivo',
  temDesenho: false,
  qtdFlags: null,
  qtdCodigoDeficiencia: null,
  criadoEm: '2027-01-01T00:00:00Z',
  atualizadoEm: '2027-01-01T00:00:00Z',
};

describe('templates forms', () => {
  it('TemplateForm enforces the contract ranges and trims the name', () => {
    const form = new TemplateForm();
    form.patchValue({ codigoQr: 100000, nome: 'ab', qtdQuestoes: 201, qtdAlternativas: 1 });
    for (const campo of ['codigoQr', 'nome', 'qtdQuestoes', 'qtdAlternativas'] as const) {
      expect(form.controls[campo].invalid, campo).toBe(true);
    }
    form.patchValue({ codigoQr: 1.5 });
    expect(form.controls.codigoQr.hasError('inteiro')).toBe(true);
    form.patchValue({ codigoQr: 50, nome: '  Objetiva 20 ', qtdQuestoes: 20, qtdAlternativas: 5 });
    expect(form.valid).toBe(true);
    expect(form.payload).toEqual({
      tipo: 'Prova',
      codigoQr: 50,
      nome: 'Objetiva 20',
      qtdQuestoes: 20,
      qtdAlternativas: 5,
      versaoTxt: null,
      origemMaster: 'Arquivo',
      qtdFlags: null,
      qtdCodigoDeficiencia: null,
    });
  });

  it('TemplateForm locks everything but the name after publication or use', () => {
    const form = new TemplateForm();
    form.carregar(detalhe);
    expect(form.controls.codigoQr.enabled).toBe(true);
    form.carregar({ ...detalhe, layoutPublicado: { id: 'v1', versao: 1 } });
    expect(form.controls.codigoQr.disabled).toBe(true);
    expect(form.controls.nome.enabled).toBe(true);
    expect(form.payload.codigoQr).toBe(34);
  });

  it('TemplateForm enforces the ranges of the flags and code quantities', () => {
    const form = new TemplateForm();
    const { qtdFlags, qtdCodigoDeficiencia: codigo, versaoTxt } = form.controls;
    for (const invalido of [-1, 9, 1.5]) {
      qtdFlags.setValue(invalido);
      expect(qtdFlags.invalid, `flags ${invalido}`).toBe(true);
    }
    for (const valido of [null, 0, 8]) {
      qtdFlags.setValue(valido);
      expect(qtdFlags.valid, `flags ${valido}`).toBe(true);
    }
    // Linhas completas: 5 por linha na 1.2, 6 na 1.3.
    for (const [valor, ok] of [
      [0, true],
      [10, true],
      [7, false],
      [13, false],
      [-5, false],
    ] as const) {
      codigo.setValue(valor);
      expect(codigo.valid, `código ${valor}`).toBe(ok);
    }
    versaoTxt.setValue('1.3');
    codigo.setValue(12);
    expect(codigo.valid).toBe(true);
    codigo.setValue(10);
    expect(codigo.errors).toEqual({ mensagem: 'Use múltiplos de 6 (linhas completas).' });
  });

  it('TemplateForm starts a new drawn template without code letters and with the default flags', () => {
    const form = new TemplateForm();
    const { origemMaster, qtdFlags, qtdCodigoDeficiencia: codigo, versaoTxt, tipo } = form.controls;
    origemMaster.setValue('Desenho');
    expect([codigo.value, qtdFlags.value]).toEqual([0, null]);
    origemMaster.setValue('Arquivo');
    expect(codigo.value).toBeNull();

    // O que foi digitado não é trocado; o não digitado volta ao padrão da versão.
    codigo.setValue(5);
    codigo.markAsDirty();
    qtdFlags.setValue(2);
    origemMaster.setValue('Desenho');
    versaoTxt.setValue('1.4');
    expect([codigo.value, qtdFlags.value]).toEqual([5, null]);

    // Discursivo e questionário não têm quantidades nem desenho.
    versaoTxt.setValue('discursivo-1.0');
    expect([codigo.disabled, qtdFlags.disabled]).toEqual([true, true]);
    expect(origemMaster.invalid).toBe(true);
    expect(form.payload).toMatchObject({ qtdFlags: null, qtdCodigoDeficiencia: null });
    versaoTxt.setValue('1.2');
    expect(codigo.enabled).toBe(true);
    expect(origemMaster.valid).toBe(true);
    tipo.setValue('Qse');
    expect(origemMaster.invalid).toBe(true);
  });

  it('TemplateForm keeps the recorded quantities of a saved template when the origin changes', () => {
    const form = new TemplateForm();
    form.carregar({ ...detalhe, qtdFlags: 4, qtdCodigoDeficiencia: 10 });
    form.controls.origemMaster.setValue('Desenho');
    expect(form.payload).toMatchObject({
      origemMaster: 'Desenho',
      qtdFlags: 4,
      qtdCodigoDeficiencia: 10,
    });
  });

  it('TemplateForm returns a never published drawn template to the default quantities', () => {
    const form = new TemplateForm();
    form.carregar({ ...detalhe, origemMaster: 'Desenho', qtdFlags: 2, qtdCodigoDeficiencia: 0 });
    const { origemMaster, qtdFlags, qtdCodigoDeficiencia: codigo } = form.controls;
    origemMaster.setValue('Arquivo');
    expect(form.payload).toMatchObject({ qtdFlags: null, qtdCodigoDeficiencia: null });
    // Voltar a desenhar sem salvar recupera o gravado.
    origemMaster.setValue('Desenho');
    expect([qtdFlags.value, codigo.value]).toEqual([2, 0]);
    // Trocar a versão continua voltando ao padrão dela.
    form.controls.versaoTxt.setValue('1.3');
    expect([qtdFlags.value, codigo.value]).toEqual([null, null]);
    // O que foi digitado fica.
    codigo.setValue(5);
    codigo.markAsDirty();
    origemMaster.setValue('Arquivo');
    expect([qtdFlags.value, codigo.value]).toEqual([null, 5]);
  });

  it('TemplateForm keeps the quantities of a published drawn template that returns to the file', () => {
    const form = new TemplateForm();
    form.carregar({
      ...detalhe,
      origemMaster: 'Desenho',
      qtdFlags: 2,
      qtdCodigoDeficiencia: 0,
      layoutPublicado: { id: 'v1', versao: 1 },
    });
    form.controls.origemMaster.setValue('Arquivo');
    expect(form.payload).toMatchObject({ qtdFlags: 2, qtdCodigoDeficiencia: 0 });
  });

  it('TemplateForm locks the origin only while the template is in use', () => {
    const publicado = new TemplateForm();
    publicado.carregar({ ...detalhe, layoutPublicado: { id: 'v1', versao: 1 } });
    expect(publicado.controls.qtdFlags.disabled).toBe(true);
    expect(publicado.controls.qtdCodigoDeficiencia.disabled).toBe(true);
    expect(publicado.controls.origemMaster.enabled).toBe(true);

    const emUso = new TemplateForm();
    emUso.carregar({ ...detalhe, emUso: true });
    expect(emUso.controls.origemMaster.disabled).toBe(true);
    expect(emUso.payload.origemMaster).toBe('Arquivo');
  });

  it('CalibracaoForm sends null to inherit and compares with the defaults', () => {
    const form = new CalibracaoForm();
    expect(form.valid).toBe(true);
    expect(Object.values(form.payload)).toEqual([null, null, null, null, null]);
    form.controls.limiarMarcada.setValue(0.4);
    expect(form.mensagemOrdem).toContain('menor que o limiar de marcada');
    form.controls.limiarDuvidoso.setValue(0.3);
    expect(form.valid).toBe(true);
    form.controls.razaoRasura.setValue(1.2);
    form.controls.nivelTintaSolida.setValue(12.5);
    expect(form.controls.razaoRasura.invalid).toBe(true);
    expect(form.controls.nivelTintaSolida.invalid).toBe(true);
    form.herdarTudo();
    expect(form.valid).toBe(true);
    expect(form.payload.limiarMarcada).toBeNull();
  });

  it('ExtracaoForm builds the request with the parameters', () => {
    const form = new ExtracaoForm();
    expect(form.valid).toBe(false);
    form.preencher({ x: 120, y: 130, largura: 500, altura: 500 }, ' Nova extração ');
    expect(form.payload).toEqual({
      motivo: 'Nova extração',
      parametros: {
        qr: { x: 120, y: 130, largura: 500, altura: 500 },
        minimoAlternativas: 0,
        minimoLinhasPorColuna: 4,
      },
    });
  });

  it('CargaInicialForm omits the set to use the client default', () => {
    const form = new CargaInicialForm();
    expect(form.payload).toEqual({});
    form.controls.conjunto.setValue('saquarema');
    expect(form.payload).toEqual({ conjunto: 'saquarema' });
  });
});
