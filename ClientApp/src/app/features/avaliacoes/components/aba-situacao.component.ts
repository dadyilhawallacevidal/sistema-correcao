import { HttpContext } from '@angular/common/http';
import { Component, computed, inject, input, output, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { KpiComponent } from '@shared/components/kpi';
import { lerProblema } from '@shared/models/problema.model';
import { DataBrPipe } from '@shared/pipes/formato.pipes';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { SimuladoDetalhe, SituacaoSimulado } from '../models/avaliacoes.model';
import { SimuladosService } from '../services/simulados.service';

/** Resumo do simulado e transições da máquina de estados (contrato 2.1). */
@Component({
  selector: 'app-aba-situacao',
  imports: [RouterLink, FormSecaoComponent, KpiComponent, DataBrPipe],
  template: `
    <div class="grade-kpi kpis">
      <app-kpi rotulo="Participantes" [valor]="participantes()" />
      <app-kpi
        rotulo="Em revisão"
        [valor]="'' + simulado().pendencias.revisao"
        [tom]="simulado().pendencias.revisao ? 'warning' : undefined"
      />
      <app-kpi
        rotulo="Alertas abertos"
        [valor]="'' + simulado().pendencias.alertas"
        [tom]="simulado().pendencias.alertas ? 'warning' : undefined"
      />
      <app-kpi
        rotulo="Cartões com erro"
        [valor]="'' + simulado().pendencias.erros"
        [tom]="simulado().pendencias.erros ? 'danger' : undefined"
      />
    </div>

    <app-form-secao titulo="Situação do simulado">
      <ul class="lista">
        <li>
          Aplicação: {{ simulado().periodoInicio | dataBr }} a {{ simulado().periodoFim | dataBr }}
        </li>
        <li>Prova: {{ simulado().temProva ? 'definida' : 'não definida' }}</li>
        <li>Gabarito: {{ simulado().gabaritoCompleto ? 'completo' : 'incompleto' }}</li>
      </ul>
      @if (podeGerir()) {
        <div class="row">
          @switch (simulado().situacao) {
            @case ('Rascunho') {
              <button
                type="button"
                class="btn btn-primary"
                [disabled]="ocupado()"
                (click)="transicionar('EmAplicacao')"
              >
                Iniciar aplicação
              </button>
              <a
                class="btn btn-secondary"
                [routerLink]="['/avaliacoes/simulados', simulado().id, 'editar']"
              >
                Editar dados e turmas
              </a>
              <button type="button" class="btn btn-ghost" (click)="excluir()">Excluir</button>
            }
            @case ('EmAplicacao') {
              <button
                type="button"
                class="btn btn-primary"
                [disabled]="ocupado()"
                (click)="transicionar('Encerrado')"
              >
                Encerrar
              </button>
              <button
                type="button"
                class="btn btn-secondary"
                [disabled]="ocupado()"
                (click)="voltarParaRascunho()"
              >
                Voltar para rascunho
              </button>
              <a
                class="btn btn-secondary"
                [routerLink]="['/avaliacoes/simulados', simulado().id, 'editar']"
              >
                Editar dados
              </a>
            }
            @case ('Encerrado') {
              <button
                type="button"
                class="btn btn-secondary"
                [disabled]="ocupado()"
                (click)="transicionar('EmAplicacao')"
              >
                Reabrir
              </button>
            }
          }
        </div>
      }
    </app-form-secao>

    <app-form-secao titulo="Turmas participantes">
      <div class="table-wrap">
        <table class="tbl">
          <thead>
            <tr>
              <th>Turma</th>
              <th>Unidade</th>
              <th class="num">Alunos</th>
            </tr>
          </thead>
          <tbody>
            @for (turma of simulado().turmas; track turma.id) {
              <tr>
                <td>{{ turma.nome }}</td>
                <td>{{ turma.unidadeNome }}</td>
                <td class="num">{{ turma.alunos }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </app-form-secao>

    @if (simulado().situacao !== 'Rascunho') {
      <app-form-secao titulo="Próximos passos">
        <div class="row">
          @if (podeOperar()) {
            <a
              class="btn btn-secondary"
              routerLink="/leitura/lotes"
              [queryParams]="{ simuladoId: simulado().id }"
            >
              Lotes digitalizados
            </a>
          }
          <a
            class="btn btn-secondary"
            routerLink="/resultados"
            [queryParams]="{ simuladoId: simulado().id }"
          >
            Resultados
          </a>
        </div>
      </app-form-secao>
    }
  `,
  styles: `
    .kpis {
      margin-bottom: 1rem;
    }
    .lista {
      margin: 0 0 1rem;
      padding-left: 1.1rem;
    }
  `,
})
export class AbaSituacaoComponent {
  readonly simulado = input.required<SimuladoDetalhe>();
  readonly mudou = output<void>();

  private readonly simulados = inject(SimuladosService);
  private readonly auth = inject(AuthService);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly ocupado = signal(false);
  protected readonly podeGerir = computed(
    () =>
      this.simulado().ativo &&
      temPerfilMinimo(this.auth.perfil(), 'AdminCliente') &&
      !this.auth.restritoAUnidade(),
  );
  protected readonly podeOperar = computed(() => temPerfilMinimo(this.auth.perfil(), 'Operador'));
  protected readonly participantes = computed(
    () => '' + this.simulado().turmas.reduce((soma, t) => soma + t.alunos, 0),
  );

  protected transicionar(para: SituacaoSimulado, confirmarPendencias = false): void {
    this.ocupado.set(true);
    this.simulados
      .transicionar(
        this.simulado().id,
        { para, confirmarPendencias },
        new HttpContext().set(SEM_TOAST, true),
      )
      .subscribe({
        next: () => {
          this.ocupado.set(false);
          this.toast.sucesso('Situação atualizada.');
          this.mudou.emit();
        },
        error: (erro) => {
          this.ocupado.set(false);
          const problema = lerProblema(erro);
          if (problema.codigo !== 'pendencias') this.toast.erro(problema.title);
          else this.tratarPendencias(para, problema.title);
        },
      });
  }

  protected async voltarParaRascunho(): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Voltar para rascunho',
      'Os documentos gerados ficarão desatualizados.',
      'Voltar para rascunho',
    );
    if (ok) this.transicionar('Rascunho');
  }

  protected async excluir(): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Excluir simulado',
      `${this.simulado().nome} sai da lista.`,
      'Excluir',
      true,
    );
    if (!ok) return;
    this.simulados.desativar(this.simulado().id).subscribe(() => {
      this.toast.sucesso('Simulado excluído.');
      void this.router.navigate(['/avaliacoes/simulados']);
    });
  }

  /**
   * O 409 `pendencias` de leitura em andamento é bloqueio e só o título o distingue do
   * confirmável. A volta a rascunho não tem pendência confirmável.
   */
  private tratarPendencias(para: SituacaoSimulado, mensagem: string): void {
    if (para !== 'Rascunho' && !mensagem.includes('em leitura')) {
      void this.confirmarPendencias(para, mensagem);
      return;
    }
    const acao = para === 'Rascunho' ? 'voltar a rascunho' : 'encerrar';
    this.toast.erro(
      `Há leitura de cartões em andamento. Aguarde a conclusão dos lotes para ${acao}.`,
    );
  }

  private async confirmarPendencias(para: SituacaoSimulado, mensagem: string): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Há pendências',
      mensagem,
      'Encerrar assim mesmo',
      true,
    );
    if (ok) this.transicionar(para, true);
  }
}
