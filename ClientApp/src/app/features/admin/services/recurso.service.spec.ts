import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { EmpresasService, UsuariosService } from './admin.services';

describe('admin services', () => {
  let servidor: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    servidor = TestBed.inject(HttpTestingController);
  });

  afterEach(() => servidor.verify());

  it('sends pagination and search, omitting empty filters', () => {
    TestBed.inject(EmpresasService).listar({ pagina: 2, tamanho: 20, busca: 'ino', ativo: '' }).subscribe();
    servidor.expectOne('/api/v1/empresas?pagina=2&tamanho=20&busca=ino').flush({});
  });

  it('walks every page when listing all', () => {
    let total = 0;
    TestBed.inject(EmpresasService).listarTodos().subscribe((l) => (total = l.length));
    servidor.expectOne('/api/v1/empresas?pagina=1&tamanho=100').flush({ itens: [1, 2], total: 101, pagina: 1, tamanho: 100 });
    servidor.expectOne('/api/v1/empresas?pagina=2&tamanho=100').flush({ itens: [3], total: 101, pagina: 2, tamanho: 100 });
    expect(total).toBe(3);
  });

  it('uses the contract routes for password reset, links, profiles and logo', () => {
    const usuarios = TestBed.inject(UsuariosService);
    usuarios.redefinirSenha('u').subscribe();
    usuarios.vincular('u', 'c', null).subscribe();
    usuarios.perfis().subscribe();
    TestBed.inject(EmpresasService).enviarLogo('e', new File(['x'], 'a.png')).subscribe();
    servidor.expectOne('/api/v1/usuarios/u/redefinir-senha').flush({});
    expect(servidor.expectOne('/api/v1/usuarios/u/vinculos/c').request.body).toEqual({ unidadeId: null });
    servidor.expectOne('/api/v1/perfis').flush([]);
    const logo = servidor.expectOne('/api/v1/empresas/e/logo');
    expect(logo.request.method).toBe('PUT');
    expect((logo.request.body as FormData).has('arquivo')).toBe(true);
    logo.flush({});
  });
});
