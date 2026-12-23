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
