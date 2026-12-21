import { Component, input, output } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { CampoConfig } from '@shared/models/campo.model';
import { TrocarSenhaForm } from '../../forms/trocar-senha.form';

@Component({
  selector: 'app-senha-cartao',
  imports: [ReactiveFormsModule, DynamicFormComponent],
  template: `
    <form class="card cartao" [formGroup]="formulario()" (ngSubmit)="salvar.emit()" novalidate>
      <h2>Trocar senha</h2>
      @if (obrigatoria()) {
        <div class="alert alert-warning">Defina uma senha própria para continuar.</div>
      }
      @if (erro()) {
        <div class="alert alert-danger" role="alert">{{ erro() }}</div>
      }
      <app-dynamic-form [formulario]="formulario()" [campos]="campos" [colunas]="1" />
      <button type="submit" class="btn btn-primary btn-lg btn-block" [disabled]="enviando()">Salvar nova senha</button>
      <button type="button" class="btn btn-ghost btn-block" (click)="cancelar.emit()">
        {{ obrigatoria() ? 'Sair' : 'Cancelar' }}
      </button>
    </form>
  `,
  styles: `
    :host {
      display: grid;
      place-items: center;
      min-height: 100vh;
      padding: 2rem 1rem;
    }
    .cartao {
      width: 100%;
      max-width: 420px;
      padding: 2rem;
      display: flex;
      flex-direction: column;
      gap: 1rem;
      border-radius: var(--radius-xl);
      box-shadow: var(--shadow-lg);
    }
  `,
})
export class SenhaCartaoComponent {
  readonly formulario = input.required<TrocarSenhaForm>();
  readonly obrigatoria = input(false);
  readonly erro = input('');
  readonly enviando = input(false);
  readonly salvar = output<void>();
  readonly cancelar = output<void>();

  protected readonly campos: CampoConfig[] = [
    { nome: 'senhaAtual', rotulo: 'Senha atual', tipo: 'password', autocomplete: 'current-password' },
    {
      nome: 'novaSenha',
      rotulo: 'Nova senha',
      tipo: 'password',
      autocomplete: 'new-password',
      ajuda: '10 a 128 caracteres, com maiúscula, minúscula e número.',
    },
    { nome: 'confirmacao', rotulo: 'Confirme a nova senha', tipo: 'password', autocomplete: 'new-password' },
  ];
}
