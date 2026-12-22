import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { SeletorComponent } from '@shared/components/seletor';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { IdentificarForm } from '../forms/identificar.form';

/** Vincula o cartão a um simulado e a um aluno (contrato, item 62). */
@Component({
  selector: 'app-identificar-cartao',
  imports: [ReactiveFormsModule, SeletorComponent],
  template: `
    <div class="card">
      <div class="card-head"><h3>Vincular aluno</h3></div>
      <form class="card-body stack" [formGroup]="form" (ngSubmit)="enviar()" novalidate>
        <app-seletor rotulo="Simulado" [fonte]="simulados" formControlName="simuladoId" />
        <app-seletor rotulo="Aluno" placeholder="Nome ou matrícula" [fonte]="alunos" formControlName="alunoId" />
        @if (faltando()) {
          <span class="erro" role="alert">Escolha o simulado e o aluno.</span>
        }
        <div>
          <button type="submit" class="btn btn-primary" [disabled]="ocupado()">Vincular e ler</button>
        </div>
      </form>
    </div>
  `,
})
export class IdentificarCartaoComponent implements OnInit {
  readonly simuladoId = input<string>();
  readonly versao = input.required<number>();
  readonly ocupado = input(false);
  readonly identificar = output<{ simuladoId: string; alunoId: string; versao: number }>();

  private readonly fontes = inject(FontesSeletor);
  protected readonly simulados = this.fontes.simulados(() => ({ situacao: 'EmAplicacao' }));
  protected readonly alunos = this.fontes.alunos();
  protected readonly form = new IdentificarForm();
  protected readonly faltando = signal(false);

  ngOnInit(): void {
    this.form.controls.simuladoId.setValue(this.simuladoId() ?? null);
  }

  protected enviar(): void {
    this.faltando.set(this.form.invalid);
    if (this.form.valid) this.identificar.emit(this.form.payload(this.versao()));
  }
}
