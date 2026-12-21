import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '@core/services/auth.service';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { SelecaoClientesComponent } from '../../components/selecao-clientes';

@Component({
  selector: 'app-selecionar-cliente-page',
  imports: [SelecaoClientesComponent],
  template: `
    <app-selecao-clientes
      [empresa]="me()?.empresa ?? null"
      [nomeUsuario]="me()?.usuario?.nome ?? ''"
      [clientes]="me()?.clientesDisponiveis ?? []"
      [ativoId]="me()?.clienteAtivo?.id ?? null"
      [podeContinuar]="podeContinuar()"
      [ocupado]="ocupado()"
      (escolher)="escolher($event)"
      (continuar)="continuar()"
      (sair)="sair()"
    />
  `,
})
export class SelecionarClienteComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly me = this.auth.me;
  protected readonly ocupado = signal(false);
  protected readonly podeContinuar = computed(
    () => !!this.me()?.clienteAtivo || temPerfilMinimo(this.auth.perfil(), 'AdminEmpresa'),
  );

  ngOnInit(): void {
    // A tela só existe quando há o que escolher.
    const me = this.me();
    if (me?.clienteAtivo && me.clientesDisponiveis.length <= 1) this.continuar();
  }

  protected escolher(clienteId: string): void {
    if (clienteId === this.me()?.clienteAtivo?.id) {
      this.continuar();
      return;
    }
    this.ocupado.set(true);
    this.auth.trocarCliente(clienteId).subscribe({
      next: () => this.continuar(),
      error: () => this.ocupado.set(false),
    });
  }

  protected continuar(): void {
    void this.router.navigate(['/dashboard']);
  }

  protected sair(): void {
    this.auth.logout().subscribe(() => this.router.navigate(['/login']));
  }
}
