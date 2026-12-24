import { botao, configurarComMock, renderizar, textoDe } from '../../../../../testing/apoio';
import { LayoutDetalhe, LayoutResumo } from '../../models/templates.model';
import { PreviaLayoutComponent } from '../previa-layout/previa-layout.component';
import { VersoesLayoutComponent } from './versoes-layout.component';

const rascunho = {
  id: 'v2',
  versao: 2,
  situacao: 'Rascunho',
  origem: 'Desenho',
  consistente: true,
  motivo: 'Teste',
  bloqueios: ['bolha-nao-detectada'],
} as unknown as LayoutResumo;

describe('blocking warnings on a draft', () => {
  beforeEach(() => configurarComMock());

  it('disables "Publicar" with the reason', async () => {
    const fixture = await renderizar(VersoesLayoutComponent, {
      versoes: [rascunho],
      situacaoTemplate: 'Ativo',
      podeEditar: true,
      desenhado: true,
    });
    const publicar = botao(fixture.nativeElement, 'Publicar');
    expect(publicar.disabled).toBe(true);
    expect(publicar.title).toBe('A conferência da leitura reprovou.');
  });

  it('explains each blocking warning on the preview', async () => {
    const detalhe = {
      ...rascunho,
      divergencias: [],
      avisos: [
        { codigo: 'bolha-nao-detectada', mensagem: 'Bolha não lida.', bloqueante: true },
        { codigo: 'ocr-indisponivel', mensagem: 'Só um aviso.' },
      ],
      situacao: 'Rascunho',
      qr: { x: 0, y: 0, largura: 1, altura: 1 },
      largura: 2480,
      altura: 3508,
    } as unknown as LayoutDetalhe;
    const fixture = await renderizar(PreviaLayoutComponent, { detalhe });
    expect(textoDe(fixture)).toContain('Esta versão não pode ser publicada: Bolha não lida.');
    expect(textoDe(fixture)).not.toContain('não pode ser publicada: Só um aviso.');
    expect(textoDe(fixture).split('Bolha não lida.')).toHaveLength(2);
  });
});
