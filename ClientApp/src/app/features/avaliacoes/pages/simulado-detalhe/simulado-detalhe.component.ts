import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of, switchMap, tap } from 'rxjs';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { Aba, AbasComponent } from '@shared/components/abas';
import { AvisoComponent } from '@shared/components/aviso';
import { EstadoComponent } from '@shared/components/estado';
import { PageHeaderComponent } from '@shared/components/page-header';
import { formatarData } from '@shared/utils/formatar';
import { AbaDocumentosComponent } from '../../components/aba-documentos.component';
import { AbaGabaritoComponent } from '../../components/aba-gabarito.component';
import { AbaSituacaoComponent } from '../../components/aba-situacao.component';
import { SimuladoDetalhe } from '../../models/avaliacoes.model';
import { SimuladosService } from '../../services/simulados.service';

@Component({
  selector: 'app-simulado-detalhe-page',
  imports: [
    RouterLink,
    PageHeaderComponent,
    EstadoComponent,
    AbasComponent,
    AvisoComponent,
    AbaGabaritoComponent,
    AbaDocumentosComponent,
    AbaSituacaoComponent,
  ],
  templateUrl: './simulado-detalhe.component.html',
})
export class SimuladoDetalheComponent {
  readonly id = input.required<string>();
  /** `gabarito`, `documentos` ou `situacao`. */
  readonly aba = input('situacao');

  private readonly simulados = inject(SimuladosService);
  private readonly auth = inject(AuthService);

  protected readonly simulado = signal<SimuladoDetalhe | null>(null);
  protected readonly falhou = signal(false);

  protected readonly descricao = computed(() => {
    const s = this.simulado();
    return s
      ? `Código ${s.codigo} · ${s.anoLetivo} · ${formatarData(s.periodoInicio)} a ${formatarData(s.periodoFim)}`
      : '';
  });
  protected readonly abas = computed<Aba[]>(() => {
    const base = `/avaliacoes/simulados/${this.id()}`;
    const operar = temPerfilMinimo(this.auth.perfil(), 'Operador');
    return [
      ...(operar
        ? [
            { rotulo: 'Gabarito', rota: `${base}/gabarito` },
            { rotulo: 'Documentos', rota: `${base}/documentos` },
          ]
        : []),
      { rotulo: 'Situação', rota: `${base}/situacao` },
    ];
  });

  constructor() {
    toObservable(this.id)
      .pipe(
        tap(() => {
          this.simulado.set(null);
          this.falhou.set(false);
        }),
        switchMap((id) => this.simulados.detalhe(id).pipe(catchError(() => of(null)))),
        takeUntilDestroyed(),
      )
      .subscribe((s) => {
        this.simulado.set(s);
        this.falhou.set(!s);
      });
  }

  /** Após salvar ou transicionar; mantém a aba montada. */
  protected recarregar(): void {
    this.simulados.detalhe(this.id()).subscribe((s) => this.simulado.set(s));
  }
}
