import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { UploadArquivosComponent } from '@shared/components/upload-arquivos';
import { DialogoService } from '@shared/services/dialogo.service';
import { DownloadService } from '@shared/services/download.service';
import { ToastService } from '@shared/services/toast.service';
import {
  GESTOR,
  LEITOR,
  atualizar,
  botao,
  configurarComMock,
  elemento,
  entrar,
  renderizar,
  textoDe,
} from '../../../../testing/apoio';
import { mockApi } from '../../../mock/mock.interceptor';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { AlunoDetalheComponent } from './aluno-detalhe/aluno-detalhe.component';
import { AlunoFormComponent } from './aluno-form/aluno-form.component';
import { AlunosComponent } from './alunos/alunos.component';
import { ImportacaoComponent } from './importacao/importacao.component';
import { TurmaFormComponent } from './turma-form/turma-form.component';
import { TurmasComponent } from './turmas/turmas.component';

describe('cadastros pages', () => {
  beforeEach(() => {
    configurarComMock();
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });
  afterEach(() => vi.useRealTimers());

  /** Sem `whenStable`: o temporizador do toast manteria o fixture instável por 6 s. */
  const assentar = async (fixture: ComponentFixture<unknown>) => {
    await Promise.resolve();
    fixture.detectChanges();
  };

  const preencher = (campo: HTMLInputElement | HTMLSelectElement, valor: string) => {
    campo.value = valor;
    campo.dispatchEvent(new Event(campo instanceof HTMLSelectElement ? 'change' : 'input'));
  };

  it('serves every screen on the routes of the module, binding params and query', async () => {
    vi.mocked(TestBed.inject(Router).navigate).mockRestore();
    await entrar(GESTOR);
    const harness = await RouterTestingHarness.create();
    const telas: [string, string][] = [
      ['/cadastros', 'Cadastro por matrícula, turma e situação.'],
      [`/cadastros/alunos?turmaId=${IDS_PILOTO.turmaA}`, 'Carla Exemplo'],
      ['/cadastros/alunos/novo', 'Novo aluno'],
      [`/cadastros/alunos/${IDS_PILOTO.alunoAna}`, 'Ana Beatriz Exemplo'],
      [`/cadastros/alunos/${IDS_PILOTO.alunoAna}/editar`, 'Dados do aluno'],
      ['/cadastros/turmas', 'Turmas por unidade e ano letivo.'],
      ['/cadastros/turmas/nova', 'Nova turma'],
      [`/cadastros/turmas/${IDS_PILOTO.turmaB}`, '5º ano B'],
      ['/cadastros/importacao', 'Importar alunos'],
    ];
    for (const [url, esperado] of telas) {
      await harness.navigateByUrl(url);
      harness.detectChanges();
      expect(harness.routeNativeElement!.ownerDocument.body.textContent, url).toContain(esperado);
    }
    // Nove telas com carga preguiçosa passam dos 5 s padrão numa máquina ocupada.
  }, 30_000);

  it('TurmasComponent lists the classes and lets an operator create one', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TurmasComponent);
    expect(textoDe(fixture)).toContain('Mostrando 1–2 de 2');
    expect(textoDe(fixture)).toContain('E.M. Monte Alegre');
    expect(textoDe(fixture)).toContain('+ Nova turma');
  });

  it('TurmasComponent is read only for a reader and hides the unit filter of a restricted one', async () => {
    await entrar(LEITOR);
    const fixture = await renderizar(TurmasComponent);
    expect(textoDe(fixture)).not.toContain('+ Nova turma');
    expect(textoDe(fixture)).not.toContain('Desativar');
    expect((fixture.nativeElement as HTMLElement).querySelector('app-seletor')).toBeNull();
  });

  it('TurmasComponent shows the conflict when deactivating a class with students', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TurmasComponent);
    botao(fixture.nativeElement, 'Desativar').click();
    TestBed.inject(DialogoService).atual()!.responder(true);
    await assentar(fixture);
    expect(textoDe(fixture)).toContain('Ativa');
    expect(textoDe(fixture)).not.toContain('Inativa');
  });

  it('TurmaFormComponent loads a class with the unit locked and saves it', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TurmaFormComponent, { id: IDS_PILOTO.turmaB });
    await atualizar(fixture);
    expect(elemento<HTMLInputElement>(fixture, '#campo-nome').value).toBe('B');
    expect(elemento<HTMLInputElement>(fixture, 'app-seletor input').disabled).toBe(true);
    expect(elemento<HTMLInputElement>(fixture, 'app-seletor input').value).toBe(
      'E.M. Monte Alegre',
    );
    preencher(elemento(fixture, '#campo-nome'), 'D');
    botao(fixture.nativeElement, 'Salvar').click();
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith(['/cadastros/turmas']);
  });

  it('TurmaFormComponent asks for the required fields of a new class', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(TurmaFormComponent);
    botao(fixture.nativeElement, 'Salvar').click();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Nova turma');
    expect(textoDe(fixture)).toContain('Campo obrigatório.');
  });

  it('AlunosComponent lists, filters by the class of the query string and deactivates', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(AlunosComponent, { turmaId: IDS_PILOTO.turmaA });
    expect(textoDe(fixture)).toContain('Carla Exemplo');
    expect(textoDe(fixture)).not.toContain('Bruno Exemplo');

    botao(fixture.nativeElement, 'Desativar').click();
    TestBed.inject(DialogoService).atual()!.responder(true);
    await assentar(fixture);
    expect(textoDe(fixture)).toContain('Reativar');
  });

  it('AlunoFormComponent explains the situation and shows the duplicate error of the server', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(AlunoFormComponent, { id: IDS_PILOTO.alunoAna });
    await atualizar(fixture);
    expect(elemento<HTMLInputElement>(fixture, '#campo-matricula').value).toBe('2019004471');
    const situacao = elemento<HTMLSelectElement>(fixture, '#campo-situacao');
    situacao.selectedIndex = 1;
    situacao.dispatchEvent(new Event('change'));
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Fica fora dos cartões e da lista de presença.');

    preencher(elemento(fixture, '#campo-matricula'), '2019004502');
    botao(fixture.nativeElement, 'Salvar').click();
    await assentar(fixture);
    const toasts = TestBed.inject(ToastService).toasts();
    expect(toasts.map((x) => x.mensagem).join()).toContain('matrícula');
    expect(TestBed.inject(Router).navigate).not.toHaveBeenCalled();
  });

  it('AlunoDetalheComponent shows the student with the class and unit', async () => {
    await entrar(LEITOR);
    const fixture = await renderizar(AlunoDetalheComponent, { id: IDS_PILOTO.alunoAna });
    const texto = textoDe(fixture);
    expect(texto).toContain('Ana Beatriz Exemplo');
    expect(texto).toContain('5º ano B');
    expect(texto).toContain('E.M. Monte Alegre');
    expect(texto).not.toContain('Editar');
  });

  it('ImportacaoComponent goes from the file to the summary following the jobs', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(ImportacaoComponent);
    preencher(elemento(fixture, '#campo-anoLetivo'), '2027');
    const upload = fixture.debugElement.query(By.directive(UploadArquivosComponent))
      .componentInstance as UploadArquivosComponent;
    upload.adicionar([new File(['x'], 'alunos.xlsx')]);
    await atualizar(fixture);
    botao(fixture.nativeElement, 'Enviar planilha').click();
    await vi.waitFor(async () => {
      await atualizar(fixture);
      expect(textoDe(fixture)).toContain('Colunas de alunos.xlsx (10 linhas)');
    });
    expect(elemento<HTMLSelectElement>(fixture, '#campo-mapeamento-Unidade').value).toContain(
      'INEP',
    );

    vi.useFakeTimers();
    const passar = () => {
      for (let i = 0; i < 3; i++) {
        vi.advanceTimersByTime(2000);
        fixture.detectChanges();
      }
    };
    botao(fixture.nativeElement, 'Validar').click();
    fixture.detectChanges();
    expect(textoDe(fixture)).toContain('Validação da importação');
    passar();
    expect(textoDe(fixture)).toContain('Prontas para importar');
    expect(textoDe(fixture)).toContain('Turma não cadastrada.');
    expect(textoDe(fixture)).toContain('Importar 4 linha(s)');
    const ignorar = elemento<HTMLInputElement>(fixture, '[formcontrolname="ignorarAvisos"]');
    ignorar.click();
    fixture.detectChanges();
    expect(textoDe(fixture)).toContain('Importar 2 linha(s)');
    ignorar.click();
    fixture.detectChanges();

    const salvar = vi.spyOn(TestBed.inject(DownloadService), 'salvar').mockImplementation(() => {});
    botao(fixture.nativeElement, 'Baixar relatório (CSV)').click();
    expect(salvar).toHaveBeenCalledWith(expect.anything(), 'importacao-relatorio.csv');

    botao(fixture.nativeElement, 'Importar 4 linha(s)').click();
    TestBed.inject(DialogoService).atual()!.responder(true);
    await Promise.resolve();
    fixture.detectChanges();
    passar();
    expect(textoDe(fixture)).toContain('Importação concluída.');
    expect(textoDe(fixture)).toContain('Alunos importados');
  });

  it('ImportacaoComponent cancels before writing anything', async () => {
    await entrar(GESTOR);
    const fixture = await renderizar(ImportacaoComponent);
    preencher(elemento(fixture, '#campo-anoLetivo'), '2027');
    const upload = fixture.debugElement.query(By.directive(UploadArquivosComponent))
      .componentInstance as UploadArquivosComponent;
    upload.adicionar([new File(['x'], 'alunos.xlsx')]);
    await atualizar(fixture);
    botao(fixture.nativeElement, 'Enviar planilha').click();
    await vi.waitFor(async () => {
      await atualizar(fixture);
      expect(textoDe(fixture)).toContain('Cancelar importação');
    });
    const chamadas = vi.spyOn(mockApi, 'responder');
    botao(fixture.nativeElement, 'Cancelar importação').click();
    TestBed.inject(DialogoService).atual()!.responder(true);
    await assentar(fixture);
    expect(chamadas.mock.calls[0][0]).toBe('DELETE');
    expect(textoDe(fixture)).toContain('Enviar planilha');
  });
});
