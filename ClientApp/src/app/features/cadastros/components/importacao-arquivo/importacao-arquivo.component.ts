import { HttpContext } from '@angular/common/http';
import { Component, DestroyRef, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { UploadArquivosComponent } from '@shared/components/upload-arquivos';
import { FORMULARIO } from '@shared/forms/envio';
import { aplicarErrosServidor } from '@shared/forms/erros';
import { CampoConfig } from '@shared/models/campo.model';
import { lerProblema } from '@shared/models/problema.model';
import { ImportacaoArquivoForm } from '../../forms/importacao.form';
import { ImportacaoEnviada, LIMITE_PLANILHA_BYTES } from '../../models/cadastros.model';
import { ImportacoesAlunosService } from '../../services/cadastros.services';

/** Passo 1: planilha e ano letivo. */
@Component({
  selector: 'app-importacao-arquivo',
  imports: [
    ReactiveFormsModule,
    AvisoComponent,
    FormSecaoComponent,
    DynamicFormComponent,
    UploadArquivosComponent,
    FormAcoesComponent,
  ],
  template: `
    @if (erros()) {
      <app-aviso tipo="danger">{{ erros() }}</app-aviso>
    }
    <form [formGroup]="form" (ngSubmit)="enviar()" novalidate>
      <app-form-secao titulo="Arquivo">
        <app-dynamic-form [formulario]="form" [campos]="campos" />
        <app-upload-arquivos
          rotulo="Arraste a planilha ou clique para escolher"
          ajuda="XLSX até 20 MB e 50.000 linhas; primeira planilha, com o cabeçalho na linha 1."
          [aceitos]="['.xlsx']"
          [tamanhoMaximo]="limite"
          [(arquivos)]="arquivos"
          [progresso]="progresso()"
        />
      </app-form-secao>
      <app-form-acoes>
        <button
          type="submit"
          class="btn btn-primary"
          [disabled]="!arquivos().length || progresso() !== null"
        >
          Enviar planilha
        </button>
      </app-form-acoes>
    </form>
  `,
  styles: `
    app-upload-arquivos {
      display: block;
      margin-top: 1rem;
    }
  `,
})
export class ImportacaoArquivoComponent {
  readonly enviada = output<ImportacaoEnviada>();

  private readonly importacoes = inject(ImportacoesAlunosService);
  private readonly destruir = inject(DestroyRef);

  protected readonly form = new ImportacaoArquivoForm();
  protected readonly limite = LIMITE_PLANILHA_BYTES;
  protected readonly arquivos = signal<File[]>([]);
  protected readonly progresso = signal<number | null>(null);
  protected readonly erros = signal('');
  protected readonly campos: CampoConfig[] = [
    {
      nome: 'anoLetivo',
      rotulo: 'Ano letivo',
      tipo: 'number',
      ajuda: 'As turmas da planilha são procuradas neste ano.',
    },
  ];

  protected enviar(): void {
    const arquivo = this.arquivos()[0];
    if (this.form.invalid || !arquivo) {
      this.form.markAllAsTouched();
      return;
    }
    this.erros.set('');
    this.progresso.set(0);
    this.importacoes
      .enviar(arquivo, this.form.getRawValue().anoLetivo!, new HttpContext().set(FORMULARIO, true))
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: ({ progresso, resposta }) => {
          this.progresso.set(progresso);
          if (resposta) this.enviada.emit(resposta);
        },
        // 413 e 415 viram toast; o 400 aparece na tela.
        error: (erro) => {
          this.progresso.set(null);
          this.erros.set(aplicarErrosServidor(this.form, lerProblema(erro)).join(' '));
        },
      });
  }
}
