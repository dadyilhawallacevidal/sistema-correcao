import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DocumentoDesenho } from '../../models/desenho.model';
import { DesenhoService } from './desenho.service';

const documento: DocumentoDesenho = {
  versaoEsquema: 1,
  pagina: { largura: 2480, altura: 3508 },
  bolha: { raio: 23, espessura: 3 },
  elementos: [],
};

describe('DesenhoService', () => {
  let service: DesenhoService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(DesenhoService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads, saves and renders the drawing of a template', () => {
    service.obter('t1').subscribe();
    expect(http.expectOne('/api/v1/templates/t1/desenho').request.method).toBe('GET');

    service.salvar('t1', { revisao: 2, documento }).subscribe();
    const salvar = http.expectOne('/api/v1/templates/t1/desenho').request;
    expect(salvar.method).toBe('PUT');
    expect(salvar.body).toEqual({ revisao: 2, documento });

    service.renderizar('t1', { revisao: 3, motivo: 'Cartão do 2º bimestre' }).subscribe();
    const renderizar = http.expectOne('/api/v1/templates/t1/desenho/renderizar').request;
    expect(renderizar.method).toBe('POST');
    expect(renderizar.body).toEqual({ revisao: 3, motivo: 'Cartão do 2º bimestre' });
  });

  it('asks for the preview as a blob', () => {
    service.previa('t1').subscribe();
    const pedido = http.expectOne('/api/v1/templates/t1/desenho/previa').request;
    expect(pedido.method).toBe('GET');
    expect(pedido.responseType).toBe('blob');
  });

  it('imports the drawing of another template', () => {
    service.importarDe('t1', 't2', { revisao: 0 }).subscribe();
    const pedido = http.expectOne('/api/v1/templates/t1/desenho/importar-de/t2').request;
    expect(pedido.method).toBe('POST');
    expect(pedido.body).toEqual({ revisao: 0 });
  });
});
