import { Component, input, output } from '@angular/core';
import { ClienteDisponivel, Marca } from '@core/models/auth.model';
import { MarcaComponent } from '@shared/components/marca';

@Component({
  selector: 'app-selecao-clientes',
  imports: [MarcaComponent],
  templateUrl: './selecao-clientes.component.html',
  styleUrl: './selecao-clientes.component.scss',
})
export class SelecaoClientesComponent {
  readonly empresa = input<Marca | null>(null);
  readonly nomeUsuario = input('');
  readonly clientes = input<ClienteDisponivel[]>([]);
  readonly ativoId = input<string | null>(null);
  /** Admins operam sem cliente ativo nas telas de empresa. */
  readonly podeContinuar = input(false);
  readonly ocupado = input(false);
  readonly escolher = output<string>();
  readonly continuar = output<void>();
  readonly sair = output<void>();
}
