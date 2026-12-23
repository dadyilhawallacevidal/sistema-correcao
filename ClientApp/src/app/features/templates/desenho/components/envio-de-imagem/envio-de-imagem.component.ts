import { Component, inject, output, signal, viewChild } from '@angular/core';
import { AvisoComponent } from '@shared/components/aviso';
import { UploadArquivosComponent } from '@shared/components/upload-arquivos';
import { lerProblema } from '@shared/models/problema.model';
import { ImagemDoDesenho, LIMITE_IMAGEM_BYTES } from '../../../models/desenho.model';
import { ImagensDoEditor } from '../../estado/imagens-do-editor';

/** Escolhe e envia um PNG ou JPEG; o mesmo envio serve a componente, fundo e marca d'água. */
@Component({
  selector: 'app-envio-de-imagem',
  // O `change` do campo de arquivo não é alteração do formulário em volta.
  host: { '(change)': '$event.stopPropagation()' },
  imports: [AvisoComponent, UploadArquivosComponent],
  template: `
    @if (erro()) {
      <app-aviso tipo="danger">{{ erro() }}</app-aviso>
    }
    <app-upload-arquivos
      [aceitos]="['.png', '.jpg', '.jpeg']"
      [tamanhoMaximo]="limite"
      [desabilitado]="enviando()"
      [rotulo]="enviando() ? 'Enviando…' : 'Enviar imagem'"
      ajuda="PNG ou JPEG, até 5 MB e 4000 px de lado."
      (arquivosChange)="enviar($event)"
    />
  `,
  styles: `
    :host {
      display: block;
    }
  `,
})
export class EnvioDeImagemComponent {
  readonly enviada = output<ImagemDoDesenho>();

  private readonly imagens = inject(ImagensDoEditor);
  private readonly upload = viewChild(UploadArquivosComponent);

  protected readonly limite = LIMITE_IMAGEM_BYTES;
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  protected enviar(arquivos: File[]): void {
    const arquivo = arquivos[0];
    if (!arquivo) return;
    this.enviando.set(true);
    this.erro.set('');
    this.imagens.enviar(arquivo).subscribe({
      next: (imagem) => {
        this.concluir();
        this.enviada.emit(imagem);
      },
      error: (e) => {
        this.concluir();
        const problema = lerProblema(e);
        const detalhes = problema.errors?.['arquivo'] ?? [];
        this.erro.set([problema.title, ...detalhes].join(' '));
      },
    });
  }

  private concluir(): void {
    this.enviando.set(false);
    this.upload()?.limpar();
  }
}
