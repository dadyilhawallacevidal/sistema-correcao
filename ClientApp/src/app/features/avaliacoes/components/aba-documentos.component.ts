import {
  Component,
  OnInit,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { AcompanharJobComponent } from '@shared/components/acompanhar-job';
import { AvisoComponent } from '@shared/components/aviso';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { jobTerminado } from '@shared/models/job.model';
import { BytesPipe, DataHoraPipe } from '@shared/pipes/formato.pipes';
import { DownloadService } from '@shared/services/download.service';
import { JobService } from '@shared/services/job.service';
import { GerarDocumentosForm } from '../forms/documentos.form';
import { Documento, SimuladoDetalhe, TipoDocumento } from '../models/avaliacoes.model';
import { SimuladosService } from '../services/simulados.service';

const NOME_DOCUMENTO: Record<TipoDocumento, string> = {
  Cartoes: 'Cartões-resposta',
  ListaPresenca: 'Lista de presença',
};

/** Cartões por aluno e lista de presença: gera por job e baixa em PDF ou ZIP. */
@Component({
  selector: 'app-aba-documentos',
  imports: [
    ReactiveFormsModule,
    AvisoComponent,
    AcompanharJobComponent,
    FormSecaoComponent,
    BytesPipe,
    DataHoraPipe,
  ],
  template: `
    @if (!podeVer()) {
      <app-aviso tipo="info">Os documentos são visíveis a partir do perfil Operador.</app-aviso>
    } @else {
      @if (bloqueio(); as motivo) {
        <app-aviso tipo="warning">{{ motivo }}</app-aviso>
      }
      <app-form-secao titulo="Gerar documentos">
        <form [formGroup]="form" novalidate>
          <p class="ajuda">Nenhuma turma marcada = todas. Gerar de novo substitui o arquivo.</p>
          <div class="turmas">
            @for (turma of simulado().turmas; track turma.id) {
              <label class="check">
                <input type="checkbox" [formControlName]="turma.id" />
                {{ turma.nome }} · {{ turma.unidadeNome }} ({{ turma.alunos }} aluno(s))
              </label>
            }
          </div>
          <div class="row">
            <button
              type="button"
              class="btn btn-primary"
              [disabled]="!!bloqueio() || gerando()"
              (click)="gerar('Cartoes')"
            >
              Gerar cartões
            </button>
            <button
              type="button"
              class="btn btn-secondary"
              [disabled]="!!bloqueio() || gerando()"
              (click)="gerar('ListaPresenca')"
            >
              Gerar lista de presença
            </button>
          </div>
        </form>
      </app-form-secao>

      @if (jobId()) {
        <app-acompanhar-job
          class="job"
          [jobId]="jobId()"
          [permiteReprocessar]="true"
          (atualizado)="gerando.set(!terminado($event))"
          (concluido)="carregar()"
        />
      }

      <app-form-secao titulo="Arquivos gerados">
        @if (documentos() === null) {
          <p class="muted">Carregando…</p>
        } @else if (!documentos()!.length) {
          <p class="muted">Nenhum documento gerado.</p>
        } @else {
          <div class="row zips">
            @for (tipo of tiposGerados(); track tipo) {
              <button type="button" class="btn btn-sm btn-secondary" (click)="baixarZip(tipo)">
                Baixar ZIP · {{ nome(tipo) }}
              </button>
            }
          </div>
          <div class="table-wrap">
            <table class="tbl">
              <thead>
                <tr>
                  <th>Documento</th>
                  <th>Turma</th>
                  <th class="num">Páginas</th>
                  <th class="num">Tamanho</th>
                  <th>Gerado em</th>
                  <th><span class="sr">Ações</span></th>
                </tr>
              </thead>
              <tbody>
                @for (d of documentos(); track d.id) {
                  <tr>
                    <td>
                      {{ nome(d.tipo) }}
                      @if (d.desatualizado) {
                        <span class="pill pill-warning">Desatualizado</span>
                      }
                    </td>
                    <td>
                      {{ d.turmaNome }}<br /><small>{{ d.unidadeNome }}</small>
                    </td>
                    <td class="num">{{ d.paginas }}</td>
                    <td class="num">{{ d.tamanhoBytes | bytes }}</td>
                    <td>{{ d.geradoEm | dataHora }}</td>
                    <td class="acao">
                      <button type="button" class="btn btn-sm btn-ghost" (click)="baixar(d)">
                        Baixar PDF
                      </button>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </app-form-secao>
    }
  `,
  styles: `
    .turmas {
      display: flex;
      flex-direction: column;
      gap: 0.35rem;
      margin-bottom: 1rem;
    }
    .job {
      margin-bottom: 1rem;
    }
    .zips {
      margin-bottom: 0.75rem;
    }
  `,
})
export class AbaDocumentosComponent implements OnInit {
  readonly simulado = input.required<SimuladoDetalhe>();

  private readonly simulados = inject(SimuladosService);
  private readonly auth = inject(AuthService);
  private readonly jobs = inject(JobService);
  private readonly downloads = inject(DownloadService);

  protected readonly form = new GerarDocumentosForm({});
  protected readonly documentos = signal<Documento[] | null>(null);
  protected readonly jobId = signal<string | null>(null);
  protected readonly gerando = signal(false);

  protected readonly podeVer = computed(() => temPerfilMinimo(this.auth.perfil(), 'Operador'));
  protected readonly bloqueio = computed(() => {
    const simulado = this.simulado();
    if (!simulado.ativo) return 'Simulado excluído: só é possível baixar.';
    if (simulado.situacao === 'Encerrado') return 'Simulado encerrado: só é possível baixar.';
    if (!simulado.temProva) return 'Defina a prova na aba Gabarito antes de gerar documentos.';
    return '';
  });
  protected readonly tiposGerados = computed(() => [
    ...new Set((this.documentos() ?? []).map((d) => d.tipo)),
  ]);

  constructor() {
    effect(() => {
      const ids = this.simulado().turmas.map((t) => t.id);
      untracked(() => this.form.definirTurmas(ids));
    });
  }

  ngOnInit(): void {
    if (!this.podeVer()) return;
    this.form.definirTurmas(this.simulado().turmas.map((t) => t.id));
    this.carregar();
    this.retomarGeracao();
  }

  protected carregar(): void {
    this.gerando.set(false);
    this.simulados.documentos(this.simulado().id).subscribe((d) => this.documentos.set(d));
  }

  protected gerar(tipo: TipoDocumento): void {
    this.gerando.set(true);
    this.simulados.gerarDocumentos(this.simulado().id, this.form.payload(tipo)).subscribe({
      next: ({ jobId }) => this.jobId.set(jobId),
      error: () => this.gerando.set(false),
    });
  }

  protected baixar(documento: Documento): void {
    this.downloads
      .baixar(this.simulados.urlDocumento(documento.id), {}, 'documento.pdf')
      .subscribe();
  }

  protected baixarZip(tipo: TipoDocumento): void {
    this.downloads
      .baixar(this.simulados.urlZip(this.simulado().id), { tipo }, 'documentos.zip')
      .subscribe();
  }

  protected nome(tipo: TipoDocumento): string {
    return NOME_DOCUMENTO[tipo];
  }

  protected terminado = jobTerminado;

  /** Quem sai da tela durante a geração volta a ver o andamento. */
  private retomarGeracao(): void {
    this.jobs.listar({ referenciaId: this.simulado().id }).subscribe(({ itens }) => {
      const emAndamento = itens.find(
        (j) => (j.tipo === 'GerarCartoes' || j.tipo === 'GerarListaPresenca') && !jobTerminado(j),
      );
      if (emAndamento && !this.jobId()) {
        this.gerando.set(true);
        this.jobId.set(emAndamento.id);
      }
    });
  }
}
