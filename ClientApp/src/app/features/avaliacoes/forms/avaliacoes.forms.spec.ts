import { aplicarErrosServidor } from '@shared/forms/erros';
import { ProvaQuestao } from '../models/avaliacoes.model';
import { GerarDocumentosForm } from './documentos.form';
import { FaixaDisciplinaForm } from './gabarito-ferramentas.form';
import { ProvaForm } from './prova.form';
import { QuestaoEdicaoForm } from './questao-edicao.form';
import { SimuladoForm } from './simulado.form';

const template = { id: 't', qtdQuestoes: 3, qtdAlternativas: 4 };

describe('SimuladoForm', () => {
  const preenchido = () => {
    const form = new SimuladoForm(2027);
    form.patchValue({ nome: ' Diagnóstica ', periodoInicio: '2027-03-09' });
    form.controls.periodoFim.setValue('2027-03-13');
    form.controls.turmaIds.setValue(['a']);
    return form;
  };

  it('requires the fields and builds a trimmed payload', () => {
    expect(new SimuladoForm().valid).toBe(false);
    const form = preenchido();
    expect(form.valid).toBe(true);
    expect(form.payload).toEqual({
      nome: 'Diagnóstica',
      anoLetivo: 2027,
      periodoInicio: '2027-03-09',
      periodoFim: '2027-03-13',
      turmaIds: ['a'],
    });
  });

  it('keeps the end date after the start date', () => {
    const form = preenchido();
    form.controls.periodoInicio.setValue('2027-04-01');
    expect(form.controls.periodoFim.errors?.['servidor']).toContain('posterior');
  });

  it('drops the classes when the school year changes', () => {
    const form = preenchido();
    form.controls.anoLetivo.setValue(2028);
    expect(form.controls.turmaIds.value).toEqual([]);
    expect(form.controls.turmaIds.valid).toBe(false);
  });
});

describe('ProvaForm', () => {
  const nova = () => {
    const form = new ProvaForm();
    form.escolherTemplate(template);
    form.preencherDisciplina(1, 3, 'LP');
    return form;
  };

  it('takes the number of questions from the template', () => {
    const form = nova();
    expect(form.questoes).toHaveLength(3);
    expect(form.controls.qtdQuestoes.value).toBe(3);
    expect(form.valid).toBe(true);
  });

  it('clears an incompatible template and the letters out of range (RN-24)', () => {
    const form = nova();
    form.aplicarImportacao([
      { numero: 1, gabarito: 'D' },
      { numero: 2, gabarito: 'B' },
    ]);
    form.controls.qtdAlternativas.setValue(2);
    expect(form.controls.templateId.value).toBeNull();
    expect(form.questoes.map((q) => q.controls.gabarito.value)).toEqual([null, 'B', null]);
    expect(form.letras).toEqual(['A', 'B']);
  });

  it('requires weight in every question or in none', () => {
    const form = nova();
    form.questoes[0].controls.peso.setValue(2);
    expect(form.controls.questoes.errors).toEqual({ pesoIncompleto: true });
    for (const q of form.questoes) q.controls.peso.setValue(1);
    expect(form.valid).toBe(true);
    expect(form.resumo.pesoTotal).toBe(3);
  });

  it('loads an exam and maps server errors to the row', () => {
    const questao = (numero: number): ProvaQuestao => ({
      numero,
      gabarito: 'A',
      disciplina: 'LP',
      assunto: null,
      peso: null,
      anulada: false,
    });
    const form = new ProvaForm();
    form.carregar({
      templateId: 't',
      templateNome: 'T',
      qtdAlternativas: 5,
      qtdQuestoes: 2,
      layoutVersaoId: null,
      pesoTotal: null,
      questoes: [questao(1), questao(2)],
    });
    expect(form.payload.questoes).toEqual([questao(1), questao(2)]);
    const sobras = aplicarErrosServidor(form, {
      status: 400,
      codigo: 'validacao',
      title: '',
      errors: { 'questoes[1].gabarito': ['inválida'] },
    });
    expect(sobras).toEqual([]);
    expect(form.questoes[1].controls.gabarito.errors).toEqual({ servidor: 'inválida' });
  });
});

describe('QuestaoEdicaoForm', () => {
  const questao: ProvaQuestao = {
    numero: 19,
    gabarito: 'D',
    disciplina: 'LP',
    assunto: null,
    peso: null,
    anulada: false,
  };

  it('sends only what changed, with the reason', () => {
    const form = new QuestaoEdicaoForm();
    form.carregar(questao, false);
    expect(form.patch).toBeNull();
    form.patchValue({ gabarito: 'B', motivo: ' digitação ' });
    expect(form.valid).toBe(true);
    expect(form.patch).toEqual({ gabarito: 'B', motivo: 'digitação' });
  });

  it('requires the reason, and the weight only when the exam uses weights', () => {
    const form = new QuestaoEdicaoForm();
    form.carregar(questao, false);
    expect(form.controls.motivo.valid).toBe(false);
    expect(form.controls.peso.valid).toBe(true);
    form.carregar({ ...questao, peso: 2 }, true);
    form.controls.peso.setValue(null);
    expect(form.controls.peso.valid).toBe(false);
  });
});

describe('small forms', () => {
  it('sends an empty list when no class is checked', () => {
    const form = new GerarDocumentosForm({});
    form.definirTurmas(['a', 'b']);
    expect(form.payload('Cartoes')).toEqual({ tipo: 'Cartoes', turmaIds: [] });
    form.controls['b'].setValue(true);
    expect(form.payload('ListaPresenca').turmaIds).toEqual(['b']);
    form.definirTurmas(['a']);
    expect(form.payload('Cartoes').turmaIds).toEqual([]);
  });

  it('rejects a reversed question range', () => {
    const form = new FaixaDisciplinaForm();
    form.setValue({ de: 5, ate: 2, disciplina: 'LP' });
    expect(form.valid).toBe(false);
    form.controls.ate.setValue(9);
    expect(form.valid).toBe(true);
  });
});
