import { Component, OnInit, inject, input } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { SeletorComponent } from '@shared/components/seletor';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { ResultadosFiltroForm } from '../forms/resultados-filtro.form';

/** Simulado, unidade e turma. */
@Component({
  selector: 'app-filtros-resultados',
  imports: [ReactiveFormsModule, SeletorComponent],
  template: `
    <form class="card card-body filtros" [formGroup]="form()" role="search">
      <app-seletor
        class="simulado"
        rotulo="Simulado"
        formControlName="simuladoId"
        [fonte]="simulados"
      />
      <app-seletor rotulo="Unidade" formControlName="unidadeId" [fonte]="unidades" />
      <app-seletor rotulo="Turma" formControlName="turmaId" [fonte]="turmas" />
    </form>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: 1rem;
    }
    .simulado {
      flex: 1;
      min-width: 260px;
    }
  `,
})
export class FiltrosResultadosComponent implements OnInit {
  readonly form = input.required<ResultadosFiltroForm>();

  private readonly fontes = inject(FontesSeletor);
  protected readonly simulados = this.fontes.simulados();
  protected readonly unidades = this.fontes.unidades();
  protected turmas = this.fontes.turmas();

  ngOnInit(): void {
    // Relido a cada busca: a lista de turmas acompanha a unidade escolhida.
    this.turmas = this.fontes.turmas(() => ({
      ativo: true,
      unidadeId: this.form().controls.unidadeId.value ?? undefined,
    }));
  }
}
