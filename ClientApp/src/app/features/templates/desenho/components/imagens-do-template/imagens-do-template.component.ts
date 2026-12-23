import { Component, computed, inject, input, output, signal } from '@angular/core';
import { AvisoComponent } from '@shared/components/aviso';
import { lerProblema } from '@shared/models/problema.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { formatarBytes } from '@shared/utils/formatar';
import { ImagemDoDesenho } from '../../../models/desenho.model';
import { EditorDesenho } from '../../estado/editor-desenho';
import { ImagensDoEditor } from '../../estado/imagens-do-editor';
import { imagensReferenciadas } from '../../utils/elementos';
import { EnvioDeImagemComponent } from '../envio-de-imagem';

/** "Imagens do template": enviar, reutilizar e apagar as que não estão em uso. */
@Component({
  selector: 'app-imagens-do-template',
  imports: [AvisoComponent, EnvioDeImagemComponent],
  templateUrl: './imagens-do-template.component.html',
  styleUrl: './imagens-do-template.component.scss',
})
export class ImagensDoTemplateComponent {
  /** Rótulo do botão que escolhe a imagem. */
  readonly acao = input('Usar');
  readonly escolhida = output<ImagemDoDesenho>();

  protected readonly imagens = inject(ImagensDoEditor);
  protected readonly editor = inject(EditorDesenho);
  private readonly dialogos = inject(DialogoService);
  protected readonly erro = signal('');

  /** Em uso: pelo desenho salvo ou pelo que está na tela. */
  protected readonly itens = computed(() => {
    const naTela = new Set(imagensReferenciadas(this.editor.documento()));
    const urls = this.imagens.urls();
    return (this.imagens.lista() ?? []).map((i) => ({
      imagem: i,
      url: urls[i.imagemId],
      emUso: i.referenciada || naTela.has(i.imagemId),
      descricao: `${i.largura} × ${i.altura} px · ${formatarBytes(i.bytes)}`,
    }));
  });

  protected async apagar(imagemId: string): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Apagar imagem',
      'A imagem é apagada do template.',
      'Apagar',
      true,
    );
    if (!ok) return;
    this.erro.set('');
    this.imagens.apagar(imagemId).subscribe({
      error: (e) => this.erro.set(lerProblema(e).title),
    });
  }
}
