import { HttpContext } from '@angular/common/http';
import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { AvisoComponent } from '@shared/components/aviso';
import { lerProblema } from '@shared/models/problema.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { DesenhoResponse } from '../../../models/desenho.model';
import { Template } from '../../../models/templates.model';
import { mensagemDaImportacao } from '../../../services/importacao-recente';
import { TemplatesService } from '../../../services/templates.service';
import { EditorDesenho } from '../../estado/editor-desenho';
import { DesenhoService } from '../../services/desenho.service';

/** Copia o desenho (ou converte o layout publicado) de um template de prova, inclusive o próprio. */
@Component({
  selector: 'app-partir-de-template',
  imports: [AvisoComponent],
  templateUrl: './partir-de-template.component.html',
  styleUrl: './partir-de-template.component.scss',
})
export class PartirDeTemplateComponent implements OnInit {
  readonly templateId = input.required<string>();
  /** Revisão lida pelo editor, para detectar edição concorrente. */
  readonly revisao = input.required<number>();
  readonly importado = output<DesenhoResponse>();
  readonly fechar = output<void>();

  private readonly templates = inject(TemplatesService);
  private readonly desenhos = inject(DesenhoService);
  private readonly dialogos = inject(DialogoService);
  private readonly editor = inject(EditorDesenho);

  protected readonly origens = signal<Template[] | null>(null);
  protected readonly erro = signal('');
  protected readonly erroAoListar = signal('');
  protected readonly enviando = signal(false);
  /** Vale quando a origem recebe o master por arquivo. */
  protected readonly recuperar = signal(true);

  ngOnInit(): void {
    this.listar();
  }

  protected listar(): void {
    this.erroAoListar.set('');
    this.templates.listarTodos({ tipo: 'Prova' }).subscribe({
      next: (todos) =>
        this.origens.set(todos.filter((t) => t.temDesenho || t.versaoLayoutPublicada !== null)),
      error: (e) => this.erroAoListar.set(lerProblema(e).title),
    });
  }

  protected async usar(origem: Template): Promise<void> {
    // O desenho novo, ainda intocado e não gravado, não é trabalho a perder.
    const temComponentes = this.revisao() > 0 && this.editor.documento().elementos.length > 0;
    if (temComponentes || this.editor.alterado()) {
      const ok = await this.dialogos.confirmar(
        'Substituir o desenho',
        `O desenho atual será substituído pelo de ${origem.codigoQr} · ${origem.nome}.` +
          (this.editor.alterado() ? ' As alterações não salvas serão perdidas.' : ''),
        'Substituir',
        true,
      );
      if (!ok) return;
    }
    this.enviando.set(true);
    this.erro.set('');
    this.desenhos
      .importarDe(
        this.templateId(),
        origem.id,
        { revisao: this.revisao(), recuperarConteudo: this.recuperar() },
        new HttpContext().set(SEM_TOAST, true),
      )
      .subscribe({
        next: (resposta) => {
          this.enviando.set(false);
          this.importado.emit(resposta);
        },
        error: (e) => {
          this.enviando.set(false);
          this.erro.set(mensagemDaImportacao(lerProblema(e)));
        },
      });
  }
}
