import { FiltroLeituraForm } from './filtro-leitura.form';
import { IdentificarForm } from './identificar.form';
import { NovoLoteForm, ReprocessarLoteForm } from './lote.form';

describe('reading forms', () => {
  it('builds the multipart body leaving empty fields out', () => {
    const form = new NovoLoteForm();
    const arquivos = [new File(['a'], 'a.pdf'), new File(['b'], 'b.pdf')];
    expect([...form.corpo(arquivos).keys()]).toEqual(['arquivos', 'arquivos']);

    form.setValue({ simuladoId: 's1', descricao: '  Turma B  ' });
    const corpo = form.corpo(arquivos);
    expect(corpo.get('simuladoId')).toBe('s1');
    expect(corpo.get('descricao')).toBe('Turma B');
    form.controls.descricao.setValue('x'.repeat(151));
    expect(form.valid).toBe(false);
  });

  it('requires a reason and at least one state to reprocess a batch', () => {
    const form = new ReprocessarLoteForm();
    expect(form.valid).toBe(false);
    form.controls.motivo.setValue('Template corrigido.');
    expect(form.payload).toEqual({
      apenas: ['Erro', 'NaoIdentificado'],
      motivo: 'Template corrigido.',
    });
    form.patchValue({ erro: false, naoIdentificado: false });
    expect(form.hasError('semEstado')).toBe(true);
    form.controls.lido.setValue(true);
    expect(form.valid).toBe(true);
  });

  it('requires simulation and student to identify a card', () => {
    const form = new IdentificarForm();
    form.controls.simuladoId.setValue('s1');
    expect(form.valid).toBe(false);
    form.controls.alunoId.setValue('a1');
    expect(form.payload(3)).toEqual({ simuladoId: 's1', alunoId: 'a1', versao: 3 });
  });

  it('mirrors the query filters without echoing them back', () => {
    const form = new FiltroLeituraForm();
    let mudancas = 0;
    form.valueChanges.subscribe(() => mudancas++);
    form.carregar('s1');
    expect(form.parametros).toEqual({ simuladoId: 's1', turmaId: null });
    expect(mudancas).toBe(0);
  });
});
