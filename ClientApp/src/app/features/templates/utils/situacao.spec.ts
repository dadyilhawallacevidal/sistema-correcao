import { TemplateDetalhe } from '../models/templates.model';
import { regrasSituacao } from './situacao';

const base = {
  situacao: 'Rascunho',
  layoutPublicado: null,
  emUso: false,
  temMaster: true,
} as TemplateDetalhe;

describe('regrasSituacao', () => {
  it('blocks activation without a published layout and explains why', () => {
    const r = regrasSituacao(base);
    expect(r.podeAtivar).toBe(false);
    expect(r.bloqueioAtivar).toContain('Publique uma versão');
    expect(r.podeArquivar).toBe(true);
    expect(r.avisos).toEqual([]);
  });

  it('allows reactivating an archived template that has a published layout', () => {
    const r = regrasSituacao({
      ...base,
      situacao: 'Arquivado',
      layoutPublicado: { id: 'v1', versao: 1 },
    });
    expect(r.podeAtivar).toBe(true);
    expect(r.podeArquivar).toBe(false);
  });

  it('warns about use, the published layout and the missing master', () => {
    const r = regrasSituacao({ ...base, situacao: 'Ativo', emUso: true, temMaster: false });
    expect(r.podeAtivar).toBe(false);
    expect(r.avisos).toHaveLength(3);
  });
});
