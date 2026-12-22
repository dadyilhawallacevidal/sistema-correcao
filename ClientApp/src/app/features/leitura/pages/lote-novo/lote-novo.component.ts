import { Component, OnInit, inject, input, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { filter, map, tap } from 'rxjs';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { PageHeaderComponent } from '@shared/components/page-header';
import { SeletorComponent } from '@shared/components/seletor';
import { UploadArquivosComponent } from '@shared/components/upload-arquivos';
import { Envio } from '@shared/forms/envio';
import { CampoConfig } from '@shared/models/campo.model';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { ToastService } from '@shared/services/toast.service';
import { NovoLoteForm } from '../../forms/lote.form';
import { LIMITES_LOTE } from '../../models/leitura.model';
import { LotesService } from '../../services/leitura.services';

@Component({
  selector: 'app-lote-novo-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    AvisoComponent,
    FormSecaoComponent,
    FormAcoesComponent,
    DynamicFormComponent,
    SeletorComponent,
    UploadArquivosComponent,
  ],
  templateUrl: './lote-novo.component.html',
})
export class LoteNovoComponent implements OnInit {
  readonly simuladoId = input<string>();

  private readonly lotes = inject(LotesService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly form = new NovoLoteForm();
  protected readonly envio = new Envio();
  protected readonly limites = LIMITES_LOTE;
  protected readonly arquivos = signal<File[]>([]);
  protected readonly progresso = signal<number | null>(null);
  protected readonly simulados = inject(FontesSeletor).simulados(() => ({ situacao: 'EmAplicacao' }));
  protected readonly campos: CampoConfig[] = [
    { nome: 'descricao', rotulo: 'Descrição (opcional)', ajuda: 'Ex.: escola e turma do maço.', inteira: true },
  ];

  ngOnInit(): void {
    this.form.controls.simuladoId.setValue(this.simuladoId() ?? null);
  }

  protected enviar(): void {
    if (!this.arquivos().length) return;
    this.envio.executar(
      this.form,
      (context) => {
        this.progresso.set(0);
        return this.lotes.enviar(this.form.corpo(this.arquivos()), context).pipe(
          tap({
            next: ({ progresso }) => this.progresso.set(progresso),
            error: () => this.progresso.set(null),
          }),
          map(({ resposta }) => resposta),
          filter((resposta) => resposta !== null),
        );
      },
      (lote) => {
        const recusados = lote.arquivos.filter((a) => !a.aceito).length;
        this.toast.sucesso(
          recusados
            ? `Lote ${lote.codigo} enviado; ${recusados} arquivo(s) recusado(s).`
            : `Lote ${lote.codigo} enviado.`,
        );
        void this.router.navigate(['/leitura/lotes', lote.id]);
      },
    );
  }
}
