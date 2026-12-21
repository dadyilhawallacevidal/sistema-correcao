import { Component, input, output } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Identidade } from '@core/models/auth.model';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { MarcaComponent } from '@shared/components/marca';
import { CampoConfig } from '@shared/models/campo.model';
import { LoginForm } from '../../forms/login.form';

@Component({
  selector: 'app-login-cartao',
  imports: [ReactiveFormsModule, DynamicFormComponent, MarcaComponent],
  templateUrl: './login-cartao.component.html',
  styleUrl: './login-cartao.component.scss',
})
export class LoginCartaoComponent {
  readonly formulario = input.required<LoginForm>();
  readonly identidade = input<Identidade | null>(null);
  readonly dominio = input('');
  readonly erro = input('');
  readonly enviando = input(false);
  readonly entrar = output<void>();

  protected readonly campos: CampoConfig[] = [
    { nome: 'email', rotulo: 'E-mail', tipo: 'email', autocomplete: 'username' },
    { nome: 'senha', rotulo: 'Senha', tipo: 'password', autocomplete: 'current-password' },
    { nome: 'manterConectado', rotulo: 'Manter conectado', tipo: 'checkbox' },
  ];
}
