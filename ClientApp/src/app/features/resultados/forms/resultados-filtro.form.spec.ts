import { ResultadosFiltroForm } from './resultados-filtro.form';

describe('ResultadosFiltroForm', () => {
  it('mirrors the route without emitting and returns only the filled values', () => {
    const form = new ResultadosFiltroForm();
    const emitidos: unknown[] = [];
    form.valueChanges.subscribe((v) => emitidos.push(v));

    form.carregar({ simuladoId: 's1', turmaId: 't1' });
    expect(form.selecao).toEqual({ simuladoId: 's1', turmaId: 't1' });
    form.carregar({});
    expect(form.selecao).toEqual({});
    expect(emitidos).toEqual([]);
  });
});
