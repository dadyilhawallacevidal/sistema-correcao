import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { MENU } from '@core/config/navegacao.config';
import { LEITOR, MARINA, configurarComMock, entrar } from '../testing/apoio';
import { IDS } from './mock/mock-dados';

const PILOTO: [url: string, titulo: string][] = [
  ['/cadastros/alunos', 'Alunos'],
  ['/cadastros/turmas', 'Turmas'],
  ['/cadastros/importacao', 'Importar alunos'],
  ['/templates', 'Templates de cartão'],
  ['/avaliacoes/simulados', 'Simulados'],
  ['/leitura/lotes', 'Lotes e fila OMR'],
  ['/leitura/revisao', 'Revisão'],
  ['/leitura/alertas', 'Alertas'],
  ['/resultados', 'Resultados'],
];

describe('pilot navigation in mock mode', () => {
  beforeEach(() => configurarComMock());

  const abrir = async (harness: RouterTestingHarness, url: string) => {
    await harness.navigateByUrl(url);
    harness.detectChanges();
    return TestBed.inject(Router).url;
  };

  it('has exactly the pilot pages enabled in the menu', () => {
    const rotas = MENU.flatMap((g) => g.itens).flatMap((i) =>
      i.rota && !/^\/(dashboard|admin)/.test(i.rota) ? [i.rota] : [],
    );
    expect(rotas).toEqual(PILOTO.map(([url]) => url));
  });

  it('opens every module page through the menu', async () => {
    await entrar(MARINA, IDS.manaus);
    const harness = await RouterTestingHarness.create();
    await abrir(harness, '/dashboard');
    const tela = harness.fixture.nativeElement as HTMLElement;
    for (const [url, titulo] of PILOTO) {
      tela.querySelector<HTMLAnchorElement>(`app-sidebar a[href="${url}"]`)!.click();
      await harness.fixture.whenStable();
      harness.detectChanges();
      // Um módulo pode redirecionar para uma subrota (ex.: o próximo cartão).
      const atual = TestBed.inject(Router).url;
      expect(atual.startsWith(url), atual).toBe(true);
      if (atual === url)
        expect(tela.querySelector('app-header .titulo')?.textContent?.trim()).toBe(titulo);
      expect(tela.querySelector('app-sidebar a.ativo')?.getAttribute('href')).toBe(url);
    }
    // Nove navegações com carga preguiçosa passam dos 5 s padrão numa máquina ocupada.
  }, 20_000);

  it('asks an admin without active client to choose one', async () => {
    await entrar(MARINA);
    const harness = await RouterTestingHarness.create();
    for (const [url] of PILOTO) expect(await abrir(harness, url)).toBe('/selecionar-cliente');
  });

  it('keeps a reader on the consultation pages of the contract', async () => {
    await entrar(LEITOR);
    const harness = await RouterTestingHarness.create();
    const permitidas = [
      '/cadastros/alunos',
      '/cadastros/turmas',
      '/avaliacoes/simulados',
      '/resultados',
    ];
    for (const [url] of PILOTO) {
      const esperada = permitidas.includes(url) ? url : '/dashboard';
      expect((await abrir(harness, url)).startsWith(esperada), url).toBe(true);
    }
    const itens = [
      ...(harness.fixture.nativeElement as HTMLElement).querySelectorAll('app-sidebar a.item'),
    ].map((a) => a.getAttribute('href'));
    expect(itens).toEqual(['/dashboard', ...permitidas, '/admin/unidades']);
  });
});
