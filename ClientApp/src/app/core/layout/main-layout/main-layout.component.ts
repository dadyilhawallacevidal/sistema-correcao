import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { filter, map, startWith, tap } from 'rxjs';
import { HeaderComponent } from '../header';
import { SidebarComponent } from '../sidebar';

/** Shell autenticado; abaixo de 820 px o menu vira gaveta. */
@Component({
  selector: 'app-main-layout',
  imports: [RouterOutlet, SidebarComponent, HeaderComponent],
  templateUrl: './main-layout.component.html',
  styleUrl: './main-layout.component.scss',
  host: { '(document:keydown.escape)': 'gaveta.set(false)' },
})
export class MainLayoutComponent {
  private readonly router = inject(Router);
  private readonly rota = inject(ActivatedRoute);
  protected readonly gaveta = signal(false);

  protected readonly pagina = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      startWith(null),
      tap(() => this.gaveta.set(false)),
      map(() => this.lerPagina()),
    ),
    { initialValue: { url: '', titulo: '', trilha: '' } },
  );

  private lerPagina() {
    let folha = this.rota;
    while (folha.firstChild) folha = folha.firstChild;
    const dados = folha.snapshot?.data ?? {};
    return {
      url: this.router.url,
      titulo: (dados['titulo'] as string) ?? '',
      trilha: (dados['trilha'] as string) ?? '',
    };
  }
}
