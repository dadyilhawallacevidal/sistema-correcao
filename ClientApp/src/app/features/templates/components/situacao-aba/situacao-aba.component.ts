import { Component, computed, inject, input, output, signal } from '@angular/core';
import { finalize } from 'rxjs';
import { AvisoComponent } from '@shared/components/aviso';
import { EstadoComponent } from '@shared/components/estado';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { TemplateDetalhe } from '../../models/templates.model';
import { TemplatesService } from '../../services/templates.service';
import { regrasSituacao } from '../../utils/situacao';

@Component({
  selector: 'app-situacao-aba',
  imports: [AvisoComponent, EstadoComponent, FormAcoesComponent, FormSecaoComponent],
  templateUrl: './situacao-aba.component.html',
  styles: `
    :host {
      display: block;
    }
  `,
})
export class SituacaoAbaComponent {
  readonly template = input.required<TemplateDetalhe>();
  readonly podeEditar = input(false);
  readonly alterada = output<void>();

  private readonly templates = inject(TemplatesService);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);

  protected readonly enviando = signal(false);
  protected readonly regras = computed(() => regrasSituacao(this.template()));

  protected async ativar(): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Ativar template',
      'Ele passa a aparecer na montagem das provas compatíveis.',
      'Ativar',
    );
    if (ok) this.mudar(this.templates.ativar(this.template().id), 'Template ativado.');
  }

  protected async arquivar(): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Arquivar template',
      'Ele sai das provas novas, mas continua lendo os cartões já emitidos.',
      'Arquivar',
      true,
    );
    if (ok) this.mudar(this.templates.arquivar(this.template().id), 'Template arquivado.');
  }

  private mudar(operacao: ReturnType<TemplatesService['ativar']>, mensagem: string): void {
    this.enviando.set(true);
    operacao.pipe(finalize(() => this.enviando.set(false))).subscribe(() => {
      this.toast.sucesso(mensagem);
      this.alterada.emit();
    });
  }
}
