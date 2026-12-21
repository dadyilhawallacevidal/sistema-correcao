import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '@core/services/auth.service';
import { IdentidadeService } from '@core/services/identidade.service';
import { lerProblema } from '@shared/models/problema.model';
import { LoginCartaoComponent } from '../../components/login-cartao';
import { LoginLadoComponent } from '../../components/login-lado';
import { LoginForm } from '../../forms/login.form';

@Component({
  selector: 'app-login-page',
  imports: [LoginLadoComponent, LoginCartaoComponent],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss',
})
export class LoginComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly identidades = inject(IdentidadeService);

  /** Rota pedida antes do login (query param). */
  readonly retorno = input<string>();

  protected readonly form = new LoginForm();
  protected readonly identidade = this.identidades.identidade;
  protected readonly dominio = this.identidades.dominio();
  protected readonly erro = signal('');
  protected readonly enviando = signal(false);

  ngOnInit(): void {
    this.identidades.carregar().subscribe();
  }

  protected entrar(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.enviando.set(true);
    this.erro.set('');
    this.auth.login(this.form.payload(this.dominio)).subscribe({
      next: (r) => {
        if (r.trocaSenhaObrigatoria) void this.router.navigate(['/trocar-senha']);
        else if (r.requerSelecaoCliente) void this.router.navigate(['/selecionar-cliente']);
        else void this.router.navigateByUrl(this.retorno() || '/dashboard');
      },
      error: (e: HttpErrorResponse) => {
        this.enviando.set(false);
        const espera = Number(e.headers?.get('Retry-After'));
        const aguarde = espera ? ` Tente novamente em ${Math.ceil(espera / 60)} min.` : '';
        this.erro.set(lerProblema(e).title + aguarde);
      },
    });
  }
}
