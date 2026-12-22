import { Observable } from 'rxjs';
import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { EstadoComponent } from '@shared/components/estado';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { PageHeaderComponent } from '@shared/components/page-header';
import { DataBrPipe, DataHoraPipe } from '@shared/pipes/formato.pipes';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { EFEITO_SITUACAO } from '../../forms/aluno.form';
import { Aluno, Turma } from '../../models/cadastros.model';
import { AlunosService, TurmasService } from '../../services/cadastros.services';

@Component({
  selector: 'app-aluno-detalhe-page',
  imports: [
    RouterLink,
    PageHeaderComponent,
    FormSecaoComponent,
    EstadoComponent,
    DataBrPipe,
    DataHoraPipe,
  ],
  templateUrl: './aluno-detalhe.component.html',
  styles: `
    dl {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
      gap: 1rem;
      margin: 0;
    }
    dt {
      color: var(--text-2);
      font-size: var(--fs-xs);
    }
    dd {
      margin: 0;
    }
  `,
})
export class AlunoDetalheComponent implements OnInit {
  readonly id = input.required<string>();

  private readonly alunos = inject(AlunosService);
  private readonly turmas = inject(TurmasService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);

  protected readonly aluno = signal<Aluno | null>(null);
  protected readonly turma = signal<Turma | null>(null);
  protected readonly podeEditar = computed(() => temPerfilMinimo(this.auth.perfil(), 'Operador'));
  protected readonly efeito = EFEITO_SITUACAO;

  ngOnInit(): void {
    this.carregar();
  }

  protected async alternar(): Promise<void> {
    const aluno = this.aluno()!;
    if (aluno.ativo) {
      const ok = await this.dialogos.confirmar(
        'Desativar aluno',
        `${aluno.nome} sai das listas ativas. Cartões e resultados permanecem.`,
        'Desativar',
        true,
      );
      if (!ok) return;
    }
    const { matricula, nome, dataNascimento, turmaId, situacao } = aluno;
    const operacao: Observable<unknown> = aluno.ativo
      ? this.alunos.desativar(aluno.id)
      : this.alunos.atualizar(aluno.id, {
          matricula,
          nome,
          dataNascimento,
          turmaId,
          situacao,
          ativo: true,
        });
    operacao.subscribe({
      next: () => {
        this.toast.sucesso(aluno.ativo ? 'Aluno desativado.' : 'Aluno reativado.');
        this.carregar();
      },
      error: () => undefined,
    });
  }

  private carregar(): void {
    this.alunos.obter(this.id()).subscribe({
      next: (aluno) => {
        this.aluno.set(aluno);
        this.turmas.obter(aluno.turmaId).subscribe((turma) => this.turma.set(turma));
      },
      // 404 (outro cliente ou unidade): o toast já saiu; volta para a lista.
      error: () => void this.router.navigate(['/cadastros/alunos']),
    });
  }
}
