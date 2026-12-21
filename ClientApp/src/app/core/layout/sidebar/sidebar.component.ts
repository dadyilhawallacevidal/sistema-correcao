import { Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MarcaComponent } from '@shared/components/marca';
import { MENU, ItemMenu } from '../../config/navegacao.config';
import { temPerfilMinimo } from '../../models/perfil.model';
import { AuthService } from '../../services/auth.service';

@Component({
  selector: 'app-sidebar',
  imports: [RouterLink, MarcaComponent],
  templateUrl: './sidebar.component.html',
  styleUrl: './sidebar.component.scss',
})
export class SidebarComponent {
  readonly urlAtual = input.required<string>();
  readonly navegou = output<void>();

  private readonly auth = inject(AuthService);
  protected readonly me = this.auth.me;

  /** Itens sem permissão somem; módulos futuros aparecem desabilitados. */
  protected readonly grupos = computed(() => {
    const perfil = this.auth.perfil();
    return MENU.map((g) => ({
      ...g,
      itens: g.itens.filter((i) => !i.perfilMinimo || temPerfilMinimo(perfil, i.perfilMinimo)),
    })).filter((g) => g.itens.length > 0);
  });

  /** A troca só faz sentido com mais de uma opção (ou nenhuma ativa). */
  protected readonly podeTrocar = computed(() => {
    const me = this.me();
    const total = me?.clientesDisponiveis.length ?? 0;
    return total > 1 || (total === 1 && !me?.clienteAtivo);
  });

  protected ativo(item: ItemMenu): boolean {
    const url = this.urlAtual();
    return [item.rota, ...(item.tambem ?? [])].some((r) => r && url.startsWith(r));
  }
}
