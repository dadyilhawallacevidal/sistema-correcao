import { HttpContext } from '@angular/common/http';
import { Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { AcompanharJobComponent } from '@shared/components/acompanhar-job';
import { AvisoComponent } from '@shared/components/aviso';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { Envio } from '@shared/forms/envio';
import { lerProblema } from '@shared/models/problema.model';
import { ToastService } from '@shared/services/toast.service';
import { ProvaForm } from '../forms/prova.form';
import {
  Prova,
  ProvaQuestao,
  QuestaoPatchResposta,
  SimuladoDetalhe,
} from '../models/avaliacoes.model';
import { SimuladosService } from '../services/simulados.service';
import { resumirGabarito } from '../utils/gabarito';
import { GabaritoEditorComponent } from './gabarito-editor.component';
import { HistoricoGabaritoComponent } from './historico-gabarito.component';
import { ProvaTemplateComponent } from './prova-template.component';
import { QuestaoEdicaoComponent } from './questao-edicao.component';

/**
 * Rascunho: edita a prova inteira (`PUT`). Em aplicação: uma questão por vez, com
 * motivo (`PATCH`). Encerrado: só leitura.
 */
@Component({
  selector: 'app-aba-gabarito',
  imports: [
    AvisoComponent,
    AcompanharJobComponent,
    FormSecaoComponent,
    FormAcoesComponent,
    ProvaTemplateComponent,
    GabaritoEditorComponent,
    QuestaoEdicaoComponent,
    HistoricoGabaritoComponent,
  ],
  template: `
    @if (!podeVer()) {
      <app-aviso tipo="info">O gabarito é visível a partir do perfil Operador.</app-aviso>
    } @else if (carregando()) {
      <p class="muted">Carregando…</p>
    } @else if (falhou()) {
      <app-aviso tipo="danger">Não foi possível carregar a prova.</app-aviso>
    } @else if (editavel()) {
      @if (envio.erros()) {
        <app-aviso tipo="danger">{{ envio.erros() }}</app-aviso>
      }
      <!-- Sem <form> em volta: o editor tem formulários próprios e o submit subiria até aqui. -->
      <app-prova-template [form]="form" />
      <app-gabarito-editor [form]="form" />
      <app-form-acoes>
        <button
          type="button"
          class="btn btn-primary"
          [disabled]="envio.salvando()"
          (click)="salvar()"
        >
          Salvar gabarito
        </button>
      </app-form-acoes>
    } @else if (!prova()) {
      <app-aviso tipo="warning">Este simulado ainda não tem prova definida.</app-aviso>
    } @else {
      @if (jobId()) {
        <app-acompanhar-job
          class="job"
          [jobId]="jobId()"
          titulo="Recalculando resultados"
          [permiteReprocessar]="true"
        />
      }
      @if (emEdicao(); as questao) {
        <app-questao-edicao
          [simuladoId]="simulado().id"
          [questao]="questao"
          [qtdAlternativas]="prova()!.qtdAlternativas"
          [comPeso]="prova()!.pesoTotal !== null"
          (salva)="salva($event)"
          (cancelar)="emEdicao.set(null)"
        />
      }
      <app-form-secao titulo="Gabarito">
        <p class="muted">
          {{ prova()!.templateNome }} · {{ prova()!.qtdQuestoes }} questões ·
          {{ prova()!.qtdAlternativas }} respostas ·
          {{ prova()!.pesoTotal === null ? 'sem pesos' : 'soma dos pesos ' + prova()!.pesoTotal }} ·
          {{ resumo()!.anuladas }} anulada(s)
        </p>
        <div class="table-wrap">
          <table class="tbl">
            <thead>
              <tr>
                <th class="num">Q</th>
                <th>Gabarito</th>
                <th>Disciplina</th>
                <th>Assunto</th>
                <th class="num">Peso</th>
                <th>Situação</th>
                @if (podeAlterar()) {
                  <th><span class="sr">Ações</span></th>
                }
              </tr>
            </thead>
            <tbody>
              @for (q of prova()!.questoes; track q.numero) {
                <tr>
                  <td class="num mono">{{ q.numero }}</td>
                  <td class="mono">{{ q.gabarito ?? '—' }}</td>
                  <td>{{ q.disciplina }}</td>
                  <td>{{ q.assunto ?? '—' }}</td>
                  <td class="num">{{ q.peso ?? '—' }}</td>
                  <td>
                    @if (q.anulada) {
                      <span class="pill pill-warning">Anulada</span>
                    } @else {
                      <span class="pill pill-neutral">Válida</span>
                    }
                  </td>
                  @if (podeAlterar()) {
                    <td class="acao">
                      <button type="button" class="btn btn-sm btn-ghost" (click)="emEdicao.set(q)">
                        Editar
                      </button>
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
      </app-form-secao>
    }
    @if (podeVerHistorico() && prova()) {
      <app-historico-gabarito [simuladoId]="simulado().id" [versao]="versao()" />
    }
  `,
  styles: `
    .job {
      margin-bottom: 1rem;
    }
  `,
})
export class AbaGabaritoComponent implements OnInit {
  readonly simulado = input.required<SimuladoDetalhe>();
  readonly mudou = output<void>();

  private readonly simulados = inject(SimuladosService);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  protected readonly form = new ProvaForm();
  protected readonly envio = new Envio();
  protected readonly prova = signal<Prova | null>(null);
  protected readonly carregando = signal(true);
  protected readonly falhou = signal(false);
  protected readonly emEdicao = signal<ProvaQuestao | null>(null);
  protected readonly jobId = signal<string | null>(null);
  protected readonly versao = signal(0);

  protected readonly podeVer = computed(() => temPerfilMinimo(this.auth.perfil(), 'Operador'));
  protected readonly editavel = computed(
    () =>
      this.simulado().ativo &&
      this.simulado().situacao === 'Rascunho' &&
      this.podeVer() &&
      !this.auth.restritoAUnidade(),
  );
  private readonly gestor = computed(
    () =>
      this.simulado().ativo &&
      temPerfilMinimo(this.auth.perfil(), 'AdminCliente') &&
      !this.auth.restritoAUnidade(),
  );
  protected readonly podeAlterar = computed(
    () => this.gestor() && this.simulado().situacao === 'EmAplicacao',
  );
  protected readonly podeVerHistorico = computed(() =>
    temPerfilMinimo(this.auth.perfil(), 'AdminCliente'),
  );
  protected readonly resumo = computed(() => {
    const prova = this.prova();
    return prova ? resumirGabarito(prova.questoes) : null;
  });

  constructor() {
    acompanharFormulario(() => this.form);
  }

  ngOnInit(): void {
    if (!this.podeVer()) return;
    this.carregar();
  }

  protected salvar(): void {
    this.envio.executar(
      this.form,
      (context) => this.simulados.salvarProva(this.simulado().id, this.form.payload, context),
      () => {
        this.toast.sucesso('Gabarito salvo.');
        this.carregar();
        this.mudou.emit();
      },
    );
  }

  protected salva(resposta: QuestaoPatchResposta): void {
    this.emEdicao.set(null);
    this.jobId.set(resposta.jobId ?? null);
    this.versao.update((v) => v + 1);
    this.toast.sucesso(
      resposta.jobId
        ? 'Gabarito alterado. Os resultados serão recalculados.'
        : 'Gabarito alterado.',
    );
    this.carregar();
    this.mudou.emit();
  }

  private carregar(): void {
    // 404 = simulado ainda sem prova.
    this.simulados.prova(this.simulado().id, new HttpContext().set(SEM_TOAST, true)).subscribe({
      next: (prova) => {
        this.prova.set(prova);
        this.form.carregar(prova);
        this.carregando.set(false);
      },
      error: (erro) => {
        this.falhou.set(lerProblema(erro).status !== 404);
        this.carregando.set(false);
      },
    });
  }
}
