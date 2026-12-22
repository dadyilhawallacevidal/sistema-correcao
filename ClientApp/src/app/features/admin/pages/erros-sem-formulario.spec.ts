import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { ToastService } from '@shared/services/toast.service';
import { MARINA, atualizar, botao, configurarComMock, elemento, entrar, renderizar } from '../../../../testing/apoio';
import { IDS } from '../../../mock/mock-dados';
import { invalido } from '../../../mock/mock-erro';
import { mockApi } from '../../../mock/mock.interceptor';
import { ClienteFormComponent } from './cliente-form/cliente-form.component';
import { EmpresaFormComponent } from './empresa-form/empresa-form.component';
import { UsuarioFormComponent } from './usuario-form/usuario-form.component';

describe('400 outside a managed form', () => {
  beforeEach(() => {
    configurarComMock();
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  afterEach(() => vi.restoreAllMocks());

  const recusar = (metodo: string, fim: string, campo: string, mensagem: string) => {
    const original = mockApi.responder.bind(mockApi);
    vi.spyOn(mockApi, 'responder').mockImplementation((m, caminho, ...resto) => {
      if (m === metodo && caminho.includes(fim)) throw invalido({ [campo]: [mensagem] });
      return original(m, caminho, ...resto);
    });
  };
  const mensagens = () => TestBed.inject(ToastService).toasts().map((t) => t.mensagem).join(' | ');

  const escolherArquivo = (campo: HTMLInputElement) => {
    Object.defineProperty(campo, 'files', { value: [new File(['x'], 'logo.png', { type: 'image/png' })] });
    campo.dispatchEvent(new Event('change'));
  };

  for (const [nome, componente, id] of [
    ['EmpresaFormComponent', EmpresaFormComponent, IDS.inove],
    ['ClienteFormComponent', ClienteFormComponent, IDS.manaus],
  ] as const) {
    it(`${nome} reports a rejected logo`, async () => {
      await entrar(MARINA);
      const fixture = await renderizar<unknown>(componente, { id });
      recusar('PUT', '/logo', 'arquivo', 'Imagem corrompida.');
      escolherArquivo(elemento<HTMLInputElement>(fixture, 'input[type="file"]'));
      await vi.waitFor(() => expect(mensagens()).toContain('Imagem corrompida.'));
    });
  }

  it('UsuarioVinculosComponent reports a rejected link', async () => {
    await entrar(MARINA);
    const fixture = await renderizar(UsuarioFormComponent, { id: IDS.pedro });
    recusar('PUT', '/vinculos/', 'unidadeId', 'A unidade não é deste cliente.');
    const select = elemento<HTMLSelectElement>(fixture, 'app-usuario-vinculos #campo-clienteId');
    select.value = select.options[1].value;
    select.dispatchEvent(new Event('change'));
    await atualizar(fixture);
    botao(fixture.nativeElement, 'Salvar acesso').click();
    expect(mensagens()).toContain('A unidade não é deste cliente.');
  });
});
