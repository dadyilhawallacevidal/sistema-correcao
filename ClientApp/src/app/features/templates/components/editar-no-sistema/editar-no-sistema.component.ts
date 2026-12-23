import { HttpContext } from '@angular/common/http';
import { Component, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { map, of, switchMap } from 'rxjs';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { AvisoComponent } from '@shared/components/aviso';
import { lerProblema } from '@shared/models/problema.model';
import { DesenhoService } from '../../desenho/services/desenho.service';
import { TemplateDetalhe } from '../../models/templates.model';
import { ImportacaoRecente } from '../../services/importacao-recente';

/**
 * Leva um cartão enviado como arquivo para o editor, em dois cliques: o botão e a confirmação,
 * que avisa o que muda (US1.4).
 */
@Component({
  selector: 'app-editar-no-sistema',
  imports: [AvisoComponent],
  templateUrl: './editar-no-sistema.component.html',
  styles: `
    :host {
      display: block;
    }
    app-aviso {
      display: block;
      margin-bottom: 0.5rem;
    }
    label {
      display: flex;
      gap: 0.5rem;
      margin-bottom: 0.75rem;
    }
    .row {
      display: flex;
      gap: 0.5rem;
    }
  `,
})
export class EditarNoSistemaComponent {
  readonly template = input.required<TemplateDetalhe>();

  private readonly desenhos = inject(DesenhoService);
  private readonly importacoes = inject(ImportacaoRecente);
  private readonly router = inject(Router);

  protected readonly confirmando = signal(false);
  protected readonly recuperar = signal(true);
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  protected confirmar(): void {
    const { id, temDesenho } = this.template();
    const contexto = new HttpContext().set(SEM_TOAST, true);
    this.enviando.set(true);
    this.erro.set('');
    // Sem desenho guardado a revisão é 0; com ele, a gravação precisa partir da atual.
    const revisao = temDesenho ? this.desenhos.obter(id).pipe(map((d) => d.revisao)) : of(0);
    revisao
      .pipe(
        switchMap((r) =>
          this.desenhos.importarDeArquivo(
            id,
            { revisao: r, recuperarConteudo: this.recuperar() },
            contexto,
          ),
        ),
      )
      .subscribe({
        next: (resposta) => {
          this.importacoes.guardar(id, resposta);
          void this.router.navigate(['/templates', id, 'desenho']);
        },
        error: (e) => {
          this.enviando.set(false);
          const problema = lerProblema(e);
          const detalhes = Object.values(problema.errors ?? {}).flat();
          this.erro.set([problema.title, ...detalhes].join(' '));
        },
      });
  }
}
