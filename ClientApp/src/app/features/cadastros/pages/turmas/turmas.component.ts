import { Observable } from 'rxjs';
import { Component, OnInit, computed, inject, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { SeletorComponent } from '@shared/components/seletor';
import { AcaoLinha, Coluna, FILTRO_SITUACAO, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { ToastService } from '@shared/services/toast.service';
import { FiltroTurmasForm } from '../../forms/filtro-cadastros.form';
import { TURNOS, Turma } from '../../models/cadastros.model';
import { TurmasService } from '../../services/cadastros.services';

/** Anos em torno do atual: o ano letivo é cadastrado com alguma antecedência. */
function anosLetivos(): { valor: string; rotulo: string }[] {
  const atual = new Date().getFullYear();
  return [atual + 2, atual + 1, atual, atual - 1, atual - 2].map((ano) => ({
    valor: String(ano),
    rotulo: String(ano),
  }));
}

@Component({
  selector: 'app-turmas-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    SeletorComponent,
    ConsultaComponent,
  ],
  templateUrl: './turmas.component.html',
  styles: `
    .filtros {
      margin-bottom: 1rem;
    }
  `,
})
export class TurmasComponent implements OnInit {
  private readonly turmas = inject(TurmasService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly consulta = viewChild<ConsultaComponent<Turma>>(ConsultaComponent);

  protected readonly filtro = new FiltroTurmasForm();
  protected readonly unidades = inject(FontesSeletor).unidades();
  protected readonly restrito = this.auth.restritoAUnidade;
  protected readonly podeEditar = computed(() => temPerfilMinimo(this.auth.perfil(), 'Operador'));
  protected readonly buscar = (p: ParametrosListagem) =>
    this.turmas.listar({ ...p, ...this.filtro.parametros });

  protected readonly filtros: FiltroSelect[] = [
    {
      nome: 'anoLetivo',
      rotulo: 'Ano letivo',
      opcoes: [{ valor: '', rotulo: 'Todos' }, ...anosLetivos()],
    },
    {
      nome: 'turno',
      rotulo: 'Turno',
      opcoes: [{ valor: '', rotulo: 'Todos' }, ...TURNOS.map((t) => ({ valor: t, rotulo: t }))],
    },
    FILTRO_SITUACAO,
  ];

  protected readonly colunas: Coluna<Turma>[] = [
    { titulo: 'Série', texto: (t) => t.serie, ordenar: 'serie' },
    {
      titulo: 'Turma',
      texto: (t) => t.nome,
      ordenar: 'nome',
      detalhe: (t) => `Código ${t.codigo}`,
    },
    { titulo: 'Unidade', texto: (t) => t.unidadeNome },
    { titulo: 'Ano letivo', texto: (t) => String(t.anoLetivo), ordenar: 'anoLetivo' },
    { titulo: 'Turno', texto: (t) => t.turno },
    { titulo: 'Alunos', texto: (t) => String(t.quantidadeAlunos), num: true },
    {
      titulo: 'Situação',
      texto: (t) => (t.ativo ? 'Ativa' : 'Inativa'),
      pill: (t) => (t.ativo ? 'pill-success' : 'pill-neutral'),
    },
  ];

  protected readonly acoes: AcaoLinha<Turma>[] = [
    {
      rotulo: 'Alunos',
      executar: (t) =>
        void this.router.navigate(['/cadastros/alunos'], { queryParams: { turmaId: t.id } }),
    },
    {
      rotulo: () => (this.podeEditar() ? 'Editar' : 'Ver'),
      executar: (t) => void this.router.navigate(['/cadastros/turmas', t.id]),
    },
    {
      rotulo: (t) => (t.ativo ? 'Desativar' : 'Reativar'),
      executar: (t) => void this.alternar(t),
      visivel: () => this.podeEditar(),
    },
  ];

  constructor() {
    this.filtro.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.consulta()?.irPara(1));
  }

  ngOnInit(): void {
    if (this.restrito()) this.filtro.disable({ emitEvent: false });
  }

  private async alternar(turma: Turma): Promise<void> {
    if (turma.ativo) {
      const ok = await this.dialogos.confirmar(
        'Desativar turma',
        `${turma.serie} ${turma.nome} sai das listas ativas.`,
        'Desativar',
        true,
      );
      if (!ok) return;
    }
    const { unidadeId, anoLetivo, serie, nome, turno } = turma;
    const operacao: Observable<unknown> = turma.ativo
      ? this.turmas.desativar(turma.id)
      : this.turmas.atualizar(turma.id, {
          unidadeId,
          anoLetivo,
          serie,
          nome,
          turno,
          ativo: true,
        });
    // O 409 (turma com alunos ativos) já vira toast no interceptor.
    operacao.subscribe({
      next: () => {
        this.toast.sucesso(turma.ativo ? 'Turma desativada.' : 'Turma reativada.');
        this.consulta()?.recarregar();
      },
      error: () => undefined,
    });
  }
}
