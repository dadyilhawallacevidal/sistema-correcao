import { Component, computed, input } from '@angular/core';
import { KpiComponent } from '@shared/components/kpi';
import { formatarNota, formatarNumero } from '@shared/utils/formatar';
import { ResumoSimulado } from '../models/resultados.model';

/** Contagens de cartões e médias do simulado. */
@Component({
  selector: 'app-resumo-geral',
  imports: [KpiComponent],
  template: `
    <div class="grade-kpi">
      <app-kpi rotulo="Média" [valor]="media()" [detalhe]="extremos()" [destaque]="true" />
      <app-kpi
        rotulo="Participantes"
        [valor]="numero(resumo().participantes)"
        [detalhe]="semCartao()"
      />
      <app-kpi
        rotulo="Cartões lidos"
        [valor]="numero(lidos())"
        detalhe="participantes com cartão"
      />
      <app-kpi rotulo="Corrigidos" [valor]="numero(resumo().corrigidos)" [detalhe]="semNota()" />
      <app-kpi
        rotulo="Em revisão"
        [valor]="numero(resumo().pendencias.revisao)"
        [detalhe]="pendencias()"
        [tom]="resumo().pendencias.revisao ? 'warning' : undefined"
      />
    </div>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: 1rem;
    }
  `,
})
export class ResumoGeralComponent {
  readonly resumo = input.required<ResumoSimulado>();

  protected readonly numero = (valor: number) => formatarNumero(valor);
  protected readonly media = computed(() => formatarNota(this.resumo().media));
  protected readonly lidos = computed(() => this.resumo().participantes - this.resumo().semCartao);
  protected readonly extremos = computed(
    () => `menor ${formatarNota(this.resumo().menor)} · maior ${formatarNota(this.resumo().maior)}`,
  );
  protected readonly semCartao = computed(() => `${this.resumo().semCartao} sem cartão`);
  protected readonly semNota = computed(() => {
    const r = this.resumo();
    return `${r.naoCorrigidos} não corrigidos · ${r.pendentes} pendentes · ${r.erros} com erro`;
  });
  protected readonly pendencias = computed(() => {
    const p = this.resumo().pendencias;
    return `${p.alertas} alertas abertos · ${p.erros} erros de leitura`;
  });
}
