import { Component, effect, inject, input, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { SeletorComponent } from '@shared/components/seletor';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { FiltroLeituraForm } from '../forms/filtro-leitura.form';

@Component({
  selector: 'app-filtro-leitura',
  imports: [ReactiveFormsModule, SeletorComponent],
  template: `
    <form class="filtros" [formGroup]="form">
      <app-seletor rotulo="Simulado" [fonte]="simulados" formControlName="simuladoId" />
      @if (comTurma()) {
        <app-seletor rotulo="Turma" [fonte]="turmas" formControlName="turmaId" />
      }
      <ng-content />
    </form>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: 1rem;
    }
  `,
})
export class FiltroLeituraComponent {
  readonly simuladoId = input<string>();
  readonly turmaId = input<string>();
  readonly comTurma = input(false);

  private readonly fontes = inject(FontesSeletor);
  protected readonly simulados = this.fontes.simulados();
  protected readonly turmas = this.fontes.turmas();
  protected readonly form = new FiltroLeituraForm();

  constructor() {
    const router = inject(Router);
    const rota = inject(ActivatedRoute);
    effect(() => {
      const simulado = this.simuladoId();
      const turma = this.turmaId();
      // O seletor lê os próprios sinais ao receber o valor: fora do rastreio.
      untracked(() => this.form.carregar(simulado, turma));
    });
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      void router.navigate([], {
        relativeTo: rota,
        queryParams: this.form.parametros,
        queryParamsHandling: 'merge',
      });
    });
  }
}
