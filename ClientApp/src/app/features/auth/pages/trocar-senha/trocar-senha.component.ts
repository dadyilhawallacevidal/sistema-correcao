import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '@core/services/auth.service';
import { aplicarErrosServidor } from '@shared/forms/erros';
import { lerProblema } from '@shared/models/problema.model';
import { ToastService } from '@shared/services/toast.service';
import { SenhaCartaoComponent } from '../../components/senha-cartao';
import { TrocarSenhaForm } from '../../forms/trocar-senha.form';

@Component({
  selector: 'app-trocar-senha-page',
  imports: [SenhaCartaoComponent],
  template: `
    <app-senha-cartao
      [formulario]="form"
      [obrigatoria]="obrigatoria()"
      [erro]="erro()"
      [enviando]="enviando()"
      (salvar)="salvar()"
      (cancelar)="cancelar()"
    />
  `,
})
export class TrocarSenhaComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly form = new TrocarSenhaForm();
  protected readonly obrigatoria = this.auth.trocaPendente;
  protected readonly erro = signal('');
  protected readonly enviando = signal(false);

  protected salvar(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.enviando.set(true);
    this.erro.set('');
    this.auth.trocarSenha(this.form.payload).subscribe({
      next: (r) => {
        this.toast.sucesso('Senha alterada.');
        void this.router.navigate([r.requerSelecaoCliente ? '/selecionar-cliente' : '/dashboard']);
      },
      error: (e) => {
        this.enviando.set(false);
        const problema = lerProblema(e);
        if (problema.codigo === 'credenciais-invalidas') {
          this.form.controls.senhaAtual.setErrors({ servidor: 'Senha atual incorreta.' });
          this.form.controls.senhaAtual.markAsTouched();
        } else {
          const sobras = aplicarErrosServidor(this.form, problema);
          this.erro.set(problema.errors ? sobras.join(' ') : problema.title);
        }
      },
    });
  }

  protected cancelar(): void {
    if (this.obrigatoria()) {
      this.auth.logout().subscribe(() => this.router.navigate(['/login']));
    } else {
      void this.router.navigate(['/dashboard']);
    }
  }
}
