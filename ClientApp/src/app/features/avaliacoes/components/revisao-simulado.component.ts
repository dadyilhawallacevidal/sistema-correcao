import { Component, computed, input } from '@angular/core';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { DataBrPipe } from '@shared/pipes/formato.pipes';
import { TurmaRef, TemplateRef } from '@shared/models/referencias.model';
import { SimuladoPayload } from '../models/avaliacoes.model';
import { ResumoGabarito } from '../utils/gabarito';

/** Último passo do novo simulado: só leitura. */
@Component({
  selector: 'app-revisao-simulado',
  imports: [FormSecaoComponent, DataBrPipe],
  template: `
    <app-form-secao titulo="Revisão">
      <dl>
        <dt>Nome</dt>
        <dd>{{ dados().nome }}</dd>
        <dt>Ano letivo</dt>
        <dd>{{ dados().anoLetivo }}</dd>
        <dt>Aplicação</dt>
        <dd>{{ dados().periodoInicio | dataBr }} a {{ dados().periodoFim | dataBr }}</dd>
        <dt>Turmas</dt>
        <dd>{{ nomesDasTurmas() }}</dd>
        <dt>Template</dt>
        <dd>
          {{ template() ? template()!.codigoQr + ' · ' + template()!.nome : '—' }}
          ({{ qtdAlternativas() }} respostas por questão)
        </dd>
        <dt>Gabarito</dt>
        <dd>
          {{ resumo().preenchidas }} de {{ resumo().total }} respostas ·
          {{ resumo().anuladas }} anulada(s) ·
          {{ resumo().pesoTotal === null ? 'sem pesos' : 'soma dos pesos ' + resumo().pesoTotal }}
        </dd>
        <dt>Disciplinas</dt>
        <dd>{{ disciplinas() }}</dd>
      </dl>
      @if (resumo().preenchidas < resumo().total) {
        <p class="ajuda">
          O simulado nasce como rascunho. Complete o gabarito antes de iniciar a aplicação.
        </p>
      }
    </app-form-secao>
  `,
  styles: `
    dl {
      display: grid;
      grid-template-columns: max-content 1fr;
      gap: 0.4rem 1.25rem;
      margin: 0;
    }
    dt {
      color: var(--text-2);
    }
    dd {
      margin: 0;
    }
  `,
})
export class RevisaoSimuladoComponent {
  readonly dados = input.required<SimuladoPayload>();
  readonly turmas = input.required<TurmaRef[]>();
  readonly template = input.required<TemplateRef | null>();
  readonly qtdAlternativas = input.required<number>();
  readonly resumo = input.required<ResumoGabarito>();

  protected readonly nomesDasTurmas = computed(
    () =>
      this.turmas()
        .map((t) => `${t.serie} ${t.nome} (${t.unidadeNome})`)
        .join(', ') || `${this.dados().turmaIds.length} turma(s)`,
  );
  protected readonly disciplinas = computed(() =>
    this.resumo()
      .disciplinas.map((d) => `${d.disciplina}: ${d.questoes}`)
      .join(' · '),
  );
}
