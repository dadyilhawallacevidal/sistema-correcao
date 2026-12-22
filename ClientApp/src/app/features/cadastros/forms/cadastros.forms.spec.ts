import { Turma } from '../models/cadastros.model';
import { AlunoForm, dataNascimentoValida, hoje } from './aluno.form';
import { FiltroAlunosForm, FiltroTurmasForm } from './filtro-cadastros.form';
import {
  ConfirmacaoImportacaoForm,
  ImportacaoArquivoForm,
  MapeamentoForm,
} from './importacao.form';
import { TurmaForm } from './turma.form';

describe('cadastros forms', () => {
  it('TurmaForm requires unit, year, grade and name and trims the payload', () => {
    const form = new TurmaForm();
    expect(form.invalid).toBe(true);
    form.patchValue({ unidadeId: 'u1', anoLetivo: 1999, serie: '   ', nome: 'B' });
    expect(form.controls.anoLetivo.errors).toHaveProperty('min');
    expect(form.controls.serie.invalid).toBe(true);
    form.patchValue({ anoLetivo: 2027, serie: ' 5º ano ' });

    expect(form.valid).toBe(true);
    expect(form.payload).toEqual({
      unidadeId: 'u1',
      anoLetivo: 2027,
      serie: '5º ano',
      nome: 'B',
      turno: 'Matutino',
      ativo: true,
    });
  });

  it('TurmaForm keeps the unit of an existing class immutable but sends it', () => {
    const form = new TurmaForm();
    form.carregar({
      unidadeId: 'u1',
      anoLetivo: 2027,
      serie: '5º ano',
      nome: 'B',
      turno: 'Noturno',
      ativo: false,
    } as Turma);
    expect(form.controls.unidadeId.disabled).toBe(true);
    expect(form.payload).toMatchObject({ unidadeId: 'u1', turno: 'Noturno', ativo: false });
  });

  it('AlunoForm validates the enrolment code, the name and the birth date', () => {
    const form = new AlunoForm();
    form.patchValue({ matricula: '20;19', nome: 'Li', turmaId: 't1' });
    expect(form.controls.matricula.errors).toHaveProperty('pattern');
    expect(form.controls.nome.errors).toHaveProperty('minlength');
    form.patchValue({ matricula: ' ', nome: 'Ana Exemplo' });
    expect(form.controls.matricula.invalid).toBe(true);
    form.patchValue({ matricula: '2019/004.4-A', dataNascimento: '1899-12-31' });
    expect(form.controls.dataNascimento.errors).toHaveProperty('min');
    form.patchValue({ dataNascimento: '2999-01-01' });
    expect(form.controls.dataNascimento.errors).toHaveProperty('max');
    form.patchValue({ dataNascimento: '' });

    expect(form.valid).toBe(true);
    expect(form.payload).toEqual({
      matricula: '2019/004.4-A',
      nome: 'Ana Exemplo',
      dataNascimento: null,
      turmaId: 't1',
      situacao: 'Ativo',
      ativo: true,
    });
    expect(dataNascimentoValida(form.controls.dataNascimento)).toBeNull();
    form.controls.dataNascimento.setValue(hoje());
    expect(form.valid).toBe(true);
  });

  it('filter forms expose only what was chosen and drop the class when the unit changes', () => {
    expect(new FiltroTurmasForm().parametros).toEqual({ unidadeId: undefined });
    const form = new FiltroAlunosForm();
    form.controls.turmaId.setValue('t1');
    expect(form.parametros['turmaId']).toBe('t1');
    form.controls.unidadeId.setValue('u2');
    expect(form.parametros).toEqual({ unidadeId: 'u2', turmaId: undefined });
  });

  it('MapeamentoForm requires the mandatory columns and omits the unused ones', () => {
    const form = new MapeamentoForm();
    expect(form.get('mapeamento.Matricula')!.invalid).toBe(true);
    expect(form.get('mapeamento.Situacao')!.valid).toBe(true);
    form.sugerir({
      mapeamentoSugerido: {
        Matricula: 'M',
        Nome: 'N',
        Unidade: 'U',
        Turma: 'T',
        Serie: 'S',
        Turno: 'R',
      },
    });

    expect(form.valid).toBe(true);
    expect(form.payload).toEqual({
      mapeamento: {
        Matricula: 'M',
        Nome: 'N',
        Unidade: 'U',
        Turma: 'T',
        Serie: 'S',
        Turno: 'R',
      },
      atualizarExistentes: false,
    });
  });

  it('import forms require the school year and default to keeping warnings', () => {
    const arquivo = new ImportacaoArquivoForm();
    expect(arquivo.invalid).toBe(true);
    arquivo.controls.anoLetivo.setValue(2027);
    expect(arquivo.valid).toBe(true);
    expect(new ConfirmacaoImportacaoForm().payload).toEqual({ ignorarAvisos: false });
  });
});
