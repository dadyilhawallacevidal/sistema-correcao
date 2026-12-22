import { Component, computed, input } from '@angular/core';
import { EstadoDe, Maquina, classeEstado, rotuloEstado } from '@shared/utils/estados';

/** Pílula de um estado do contrato: `<app-estado maquina="cartao" [estado]="c.estado" />`. */
@Component({
  selector: 'app-estado',
  template: `<span class="pill" [class]="'pill ' + classe()">{{ rotulo() }}</span>`,
})
export class EstadoComponent<M extends Maquina> {
  readonly maquina = input.required<M>();
  readonly estado = input.required<EstadoDe<M>>();

  protected readonly rotulo = computed(() => rotuloEstado(this.maquina(), this.estado()));
  protected readonly classe = computed(() => classeEstado(this.maquina(), this.estado()));
}
