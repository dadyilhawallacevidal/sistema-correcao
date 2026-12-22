import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import {
  GESTOR,
  atualizar,
  configurarComMock,
  entrar,
  renderizar,
  textoDe,
} from '../../../../../testing/apoio';
import { IDS_PILOTO } from '../../../../mock/piloto/base';
import { corrigir } from '../../../../mock/piloto/resultados.mock';
import { ResultadosService } from '../../services/resultados.service';
import { ResultadoAlunoComponent } from './resultado-aluno.component';

describe('ResultadoAlunoComponent', () => {
  beforeEach(async () => {
    configurarComMock();
    await entrar(GESTOR);
  });

  const abrir = async (alunoId: string) => {
    const fixture = await renderizar(ResultadoAlunoComponent, {
      simuladoId: IDS_PILOTO.simulado7,
      alunoId,
    });
    await atualizar(fixture);
    return fixture;
  };

  it('shows score, disciplines, answers against the key and the annulled question', async () => {
    const fixture = await abrir(IDS_PILOTO.alunoAna);
    const texto = textoDe(fixture);
    expect(texto).toContain('Ana Beatriz Exemplo');
    expect(texto).toContain('6,82');
    expect(texto).toContain('Matemática');
    expect(fixture.nativeElement.querySelectorAll('app-tabela-questoes tbody tr')).toHaveLength(44);
  });

  it('explains the flag that prevented the correction', async () => {
    const fixture = await abrir(IDS_PILOTO.alunoCarla);
    expect(textoDe(fixture)).toContain('Marcação que impediu a correção: Ausente');
    expect(fixture.nativeElement.querySelector('app-tabela-questoes')).toBeNull();
  });

  it('points out annulled questions', async () => {
    const prova = [1, 2].map((numero) => ({
      numero,
      disciplina: 'Matemática',
      gabarito: 'A',
      peso: null,
      anulada: numero === 2,
    }));
    vi.spyOn(TestBed.inject(ResultadosService), 'obter').mockReturnValue(
      of({
        ...corrigir(prova, 'AB'),
        motivo: null,
        aluno: { id: 'a1', nome: 'Aluno Fictício', matricula: '1' },
        turmaNome: '5º ano B',
        unidadeNome: 'E.M. Monte Alegre',
        cartaoId: 'c1',
        flags: [],
        calculadoEm: null,
      }),
    );
    const fixture = await abrir('a1');
    expect(textoDe(fixture)).toContain('Anuladas (pontuam para todos): questões 2.');
    expect(textoDe(fixture)).toContain('Matrícula 1 · 5º ano B · E.M. Monte Alegre');
  });
});
