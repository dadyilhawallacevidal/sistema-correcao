import { GESTOR, configurarComMock, entrar, renderizar, textoDe } from '../../../../../testing/apoio';
import { DashboardComponent } from './dashboard.component';

describe('DashboardComponent', () => {
  beforeEach(() => configurarComMock());

  it('renders the five indicators flagged as provisional', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(DashboardComponent);
    expect(fixture.nativeElement.querySelectorAll('app-kpi').length).toBe(5);
    expect(textoDe(fixture)).toContain('Painel provisório');
    expect(textoDe(fixture)).toContain('Carla');
    expect(textoDe(fixture)).toContain('SEMED Manaus');
  });
});
