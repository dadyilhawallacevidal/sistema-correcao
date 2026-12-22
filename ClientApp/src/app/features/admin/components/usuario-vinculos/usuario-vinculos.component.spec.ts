import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { MARINA, atualizar, botao, configurarComMock, elemento, entrar, renderizar } from '../../../../../testing/apoio';
import { IDS } from '../../../../mock/mock-dados';
import { UsuariosService } from '../../services/admin.services';
import { UsuarioVinculosComponent } from './usuario-vinculos.component';

describe('UsuarioVinculosComponent unit restriction', () => {
  beforeEach(() => configurarComMock());

  const escola = 'E.M. Monte Alegre';

  async function abrir(clienteAtivo?: string) {
    await entrar(MARINA, IDS.manaus);
    const usuarios = TestBed.inject(UsuariosService);
    await firstValueFrom(usuarios.vincular(IDS.pedro, IDS.manaus, IDS.monteAlegre));
    if (clienteAtivo) await entrar(MARINA, clienteAtivo);
    const fixture = await renderizar(UsuarioVinculosComponent, { usuarioId: IDS.pedro, empresaId: IDS.inove });
    const escolher = async (campo: 'clienteId' | 'unidadeId', rotulo: string) => {
      const select = elemento<HTMLSelectElement>(fixture, `#campo-${campo}`);
      select.value = [...select.options].find((o) => o.textContent?.trim() === rotulo)!.value;
      select.dispatchEvent(new Event('change'));
      await atualizar(fixture);
    };
    const selecionada = () =>
      elemento<HTMLSelectElement>(fixture, '#campo-unidadeId').selectedOptions[0]?.textContent?.trim();
    const salvar = async () => {
      // O mock responde na hora; `whenStable` esperaria o temporizador do toast.
      botao(fixture.nativeElement, 'Salvar acesso').click();
      const vinculos = await firstValueFrom(usuarios.vinculos(IDS.pedro));
      return vinculos.find((v) => v.clienteId === IDS.manaus)!.unidadeId;
    };
    return { escolher, selecionada, salvar };
  }

  it('keeps the unit of a link whose client is not the active one', async () => {
    const tela = await abrir(IDS.seducpa);
    await tela.escolher('clienteId', 'SEMED Manaus');
    expect(tela.selecionada()).toBe(`Mantida a unidade atual: ${escola}`);
    expect(await tela.salvar()).toBe(IDS.monteAlegre);
  });

  it('preselects the current unit on the active client', async () => {
    const tela = await abrir();
    await tela.escolher('clienteId', 'SEMED Manaus');
    expect(tela.selecionada()).toBe(escola);
    expect(await tela.salvar()).toBe(IDS.monteAlegre);
  });

  it('removes the restriction only when the user picks the whole network', async () => {
    const tela = await abrir(IDS.seducpa);
    await tela.escolher('clienteId', 'SEMED Manaus');
    await tela.escolher('unidadeId', 'Rede toda');
    expect(await tela.salvar()).toBeNull();
  });
});
