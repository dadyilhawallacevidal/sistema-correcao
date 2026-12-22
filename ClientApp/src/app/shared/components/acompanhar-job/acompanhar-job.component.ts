import { Component, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { EMPTY, catchError, switchMap, tap } from 'rxjs';
import { Job, NOME_JOB } from '@shared/models/job.model';
import { lerProblema } from '@shared/models/problema.model';
import { JobService } from '@shared/services/job.service';
import { BarraProgressoComponent } from '../barra-progresso';
import { EstadoComponent } from '../estado';

/**
 * Acompanha um job por polling (2 s, 5 s após 1 min). Trocar `jobId` ou destruir
 * o componente encerra o polling anterior.
 */
@Component({
  selector: 'app-acompanhar-job',
  imports: [BarraProgressoComponent, EstadoComponent],
  template: `
    @if (jobId()) {
      <div class="card card-body" aria-live="polite">
        @if (job(); as j) {
          <div class="row between">
            <strong>{{ titulo() || nome(j) }}</strong>
            <app-estado maquina="job" [estado]="j.estado" />
          </div>
          <app-barra-progresso [valor]="percentual()" [tom]="tom()" [rotulo]="nome(j)" />
          <small>
            @if (j.total > 0) {
              {{ j.processados }} de {{ j.total }}
            }
            @if (j.falhas > 0) {
              · {{ j.falhas }} com falha
            }
          </small>
          @if (j.erro) {
            <div class="alert alert-danger" role="alert">{{ j.erro }}</div>
          }
          @if (
            permiteReprocessar() &&
            (j.estado === 'Falhou' || (j.estado === 'Concluido' && j.falhas > 0))
          ) {
            <div>
              <button type="button" class="btn btn-sm btn-secondary" (click)="reprocessar()">
                Reprocessar
              </button>
            </div>
          }
        } @else if (!erro()) {
          <small>Consultando andamento…</small>
        }
        @if (erro()) {
          <div class="alert alert-danger" role="alert">{{ erro() }}</div>
          <div>
            <button type="button" class="btn btn-sm btn-secondary" (click)="reiniciar()">
              Tentar novamente
            </button>
          </div>
        }
      </div>
    }
  `,
  styles: `
    :host {
      display: block;
    }
    .card-body {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
    }
  `,
})
export class AcompanharJobComponent {
  readonly jobId = input.required<string | null>();
  readonly titulo = input('');
  readonly permiteReprocessar = input(false);

  readonly atualizado = output<Job>();
  /** Emite também quando há `falhas` por item. */
  readonly concluido = output<Job>();
  readonly falhou = output<Job>();

  protected readonly job = signal<Job | null>(null);
  protected readonly erro = signal('');
  protected readonly percentual = computed(() => {
    const j = this.job();
    if (!j) return null;
    if (j.estado === 'Concluido') return 100;
    return j.total > 0 ? (j.processados / j.total) * 100 : j.estado === 'Falhou' ? 0 : null;
  });
  protected readonly tom = computed(() => {
    const estado = this.job()?.estado;
    return estado === 'Falhou' ? 'danger' : estado === 'Concluido' ? 'success' : 'brand';
  });

  private readonly jobs = inject(JobService);
  private readonly tentativa = signal(0);
  private readonly pedido = computed(() => ({ id: this.jobId(), tentativa: this.tentativa() }));

  constructor() {
    toObservable(this.pedido)
      .pipe(
        tap(() => {
          this.job.set(null);
          this.erro.set('');
        }),
        switchMap(({ id }) =>
          id
            ? this.jobs.acompanhar(id).pipe(
                catchError((erro) => {
                  this.erro.set(lerProblema(erro).title);
                  return EMPTY;
                }),
              )
            : EMPTY,
        ),
        takeUntilDestroyed(),
      )
      .subscribe((job) => {
        this.job.set(job);
        this.atualizado.emit(job);
        if (job.estado === 'Concluido') this.concluido.emit(job);
        if (job.estado === 'Falhou') this.falhou.emit(job);
      });
  }

  /** Recomeça a consultar o mesmo job (após reprocessar ou erro de rede). */
  reiniciar(): void {
    this.tentativa.update((n) => n + 1);
  }

  protected reprocessar(): void {
    this.jobs.reprocessar(this.jobId()!).subscribe(() => this.reiniciar());
  }

  protected nome(job: Job): string {
    return NOME_JOB[job.tipo] ?? job.tipo;
  }
}
