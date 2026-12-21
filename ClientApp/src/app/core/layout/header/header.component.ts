import { Component, ElementRef, computed, inject, input, output, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MarcaComponent } from '@shared/components/marca';
import { NOME_PERFIL } from '../../models/perfil.model';
import { AuthService } from '../../services/auth.service';

@Component({
  selector: 'app-header',
  imports: [RouterLink, MarcaComponent],
  templateUrl: './header.component.html',
  styleUrl: './header.component.scss',
  host: {
    '(keydown.escape)': 'aberto.set(false)',
    '(document:click)': 'fecharSeForDoMenu($event)',
  },
})
export class HeaderComponent {
  readonly titulo = input('');
  readonly trilha = input('');
  readonly alternarMenu = output<void>();

  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly me = this.auth.me;
  protected readonly aberto = signal(false);
  protected readonly perfil = computed(() => {
    const p = this.auth.perfil();
    return p ? NOME_PERFIL[p] : '';
  });

  private readonly elemento = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Clique fora do bloco de perfil fecha o menu. */
  protected fecharSeForDoMenu(evento: Event): void {
    const perfil = this.elemento.nativeElement.querySelector('.perfil');
    if (!perfil?.contains(evento.target as Node)) this.aberto.set(false);
  }

  protected sair(): void {
    this.auth.logout().subscribe(() => this.router.navigate(['/login']));
  }
}
