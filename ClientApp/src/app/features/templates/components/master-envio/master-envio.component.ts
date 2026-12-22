import {
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AvisoComponent } from '@shared/components/aviso';
import { UploadArquivosComponent } from '@shared/components/upload-arquivos';
import { VisualizadorImagemComponent } from '@shared/components/visualizador-imagem';
import { ToastService } from '@shared/services/toast.service';
import { LIMITE_MASTER_BYTES, TemplateDetalhe } from '../../models/templates.model';
import { TemplatesService } from '../../services/templates.service';

@Component({
  selector: 'app-master-envio',
  imports: [AvisoComponent, UploadArquivosComponent, VisualizadorImagemComponent],
  templateUrl: './master-envio.component.html',
  styles: `
    :host {
      display: block;
    }
    .grade-2 {
      align-items: start;
    }
  `,
})
export class MasterEnvioComponent implements OnInit {
  readonly template = input.required<TemplateDetalhe>();
  readonly podeEditar = input(false);
  readonly enviado = output<void>();

  private readonly templates = inject(TemplatesService);
  private readonly toast = inject(ToastService);
  private readonly destruir = inject(DestroyRef);
  private readonly upload = viewChild(UploadArquivosComponent);

  protected readonly limite = LIMITE_MASTER_BYTES;
  protected readonly arquivos = signal<File[]>([]);
  protected readonly progresso = signal<number | null>(null);
  protected readonly imagem = signal<Blob | null>(null);
  /** 409 do contrato: template em uso com master não o troca. */
  protected readonly travado = computed(() => this.template().emUso && this.template().temMaster);

  ngOnInit(): void {
    if (this.template().temMaster) this.carregar();
  }

  protected enviar(): void {
    const arquivo = this.arquivos()[0];
    if (!arquivo) return;
    this.progresso.set(0);
    this.templates
      .enviarMaster(this.template().id, arquivo)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe({
        next: ({ progresso, resposta }) => {
          this.progresso.set(progresso);
          if (!resposta) return;
          this.progresso.set(null);
          this.upload()?.limpar();
          this.toast.sucesso(`Master enviado (${resposta.largura} × ${resposta.altura}).`);
          this.carregar();
          this.enviado.emit();
        },
        error: () => this.progresso.set(null),
      });
  }

  private carregar(): void {
    this.templates.master(this.template().id).subscribe((imagem) => this.imagem.set(imagem));
  }
}
