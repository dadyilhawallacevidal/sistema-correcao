import { Component, inject, signal } from '@angular/core';
import { AcompanharJobComponent } from '@shared/components/acompanhar-job';
import { AvisoComponent } from '@shared/components/aviso';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { PageHeaderComponent } from '@shared/components/page-header';
import { PassosComponent } from '@shared/components/passos';
import { Envio } from '@shared/forms/envio';
import { Job } from '@shared/models/job.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { ImportacaoArquivoComponent } from '../../components/importacao-arquivo/importacao-arquivo.component';
import { ImportacaoMapeamentoComponent } from '../../components/importacao-mapeamento/importacao-mapeamento.component';
import { ImportacaoResumoComponent } from '../../components/importacao-resumo/importacao-resumo.component';
import { ImportacaoValidacaoComponent } from '../../components/importacao-validacao/importacao-validacao.component';
import { ConfirmacaoImportacaoForm, MapeamentoForm } from '../../forms/importacao.form';
import { Importacao, ImportacaoEnviada } from '../../models/cadastros.model';
import { ImportacoesAlunosService } from '../../services/cadastros.services';

export const PASSOS_IMPORTACAO = ['Arquivo', 'Mapear colunas', 'Validar', 'Importar'];

/** Fluxo arquivo → mapear → validar → importar (contrato 2.6 e 3.1, itens 11 a 17). */
@Component({
  selector: 'app-importacao-page',
  imports: [
    PageHeaderComponent,
    PassosComponent,
    AvisoComponent,
    FormAcoesComponent,
    AcompanharJobComponent,
    ImportacaoArquivoComponent,
    ImportacaoMapeamentoComponent,
    ImportacaoValidacaoComponent,
    ImportacaoResumoComponent,
  ],
  templateUrl: './importacao.component.html',
})
export class ImportacaoComponent {
  private readonly importacoes = inject(ImportacoesAlunosService);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);

  protected readonly passos = PASSOS_IMPORTACAO;
  /** Índice do passo atual. */
  protected readonly passo = signal(0);
  protected readonly planilha = signal<ImportacaoEnviada | null>(null);
  /** Só depois que o job do passo termina. */
  protected readonly importacao = signal<Importacao | null>(null);
  protected readonly jobId = signal<string | null>(null);
  protected readonly falhou = signal(false);
  protected readonly confirmando = signal(false);
  protected readonly envio = new Envio();
  protected readonly mapeamento = new MapeamentoForm();
  protected readonly confirmacao = new ConfirmacaoImportacaoForm();

  protected receber(planilha: ImportacaoEnviada): void {
    this.mapeamento.sugerir(planilha);
    this.planilha.set(planilha);
    this.passo.set(1);
  }

  protected mapear(): void {
    const id = this.planilha()!.id;
    this.envio.executar(
      this.mapeamento,
      (context) => this.importacoes.mapear(id, this.mapeamento.payload, context),
      ({ jobId }) => this.acompanhar(2, jobId),
    );
  }

  protected voltarAoMapeamento(): void {
    this.importacao.set(null);
    this.jobId.set(null);
    this.passo.set(1);
  }

  protected async confirmar(linhas: number): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Importar alunos',
      `${linhas} linha(s) serão gravadas no cadastro.`,
      'Importar',
    );
    if (!ok) return;
    this.confirmando.set(true);
    this.importacoes.confirmar(this.planilha()!.id, this.confirmacao.payload).subscribe({
      next: ({ jobId }) => {
        this.confirmando.set(false);
        this.acompanhar(3, jobId);
      },
      // 409 já vira toast; a pessoa pode validar de novo.
      error: () => this.confirmando.set(false),
    });
  }

  protected concluir(job: Job): void {
    this.importacoes.obter(this.planilha()!.id).subscribe((importacao) => {
      // Resposta atrasada de um job que já não é o atual.
      if (job.id === this.jobId()) this.importacao.set(importacao);
    });
  }

  protected baixarRelatorio(): void {
    this.importacoes.baixarRelatorio(this.planilha()!.id).subscribe({ error: () => undefined });
  }

  protected async cancelar(): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Cancelar importação',
      'Nada será gravado e a planilha enviada é descartada.',
      'Cancelar importação',
      true,
    );
    if (!ok) return;
    this.importacoes.desativar(this.planilha()!.id).subscribe({
      next: () => {
        this.toast.sucesso('Importação cancelada.');
        this.reiniciar();
      },
      error: () => undefined,
    });
  }

  protected reiniciar(): void {
    this.planilha.set(null);
    this.importacao.set(null);
    this.jobId.set(null);
    this.falhou.set(false);
    this.confirmacao.reset();
    this.passo.set(0);
  }

  private acompanhar(passo: number, jobId: string): void {
    this.importacao.set(null);
    this.falhou.set(false);
    this.jobId.set(jobId);
    this.passo.set(passo);
  }
}
