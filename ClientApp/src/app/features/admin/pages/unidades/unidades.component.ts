import { Observable } from 'rxjs';
import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AVISO_RESTRITO_A_UNIDADE, temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { AvisoComponent } from '@shared/components/aviso';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, Coluna, FILTRO_SITUACAO, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { Unidade } from '../../models/admin.model';
import { PILL_SITUACAO, TEXTO_SITUACAO } from '../../models/admin.page';
import { UnidadesService } from '../../services/admin.services';

@Component({
  selector: 'app-unidades-page',
  imports: [RouterLink, PageHeaderComponent, AvisoComponent, ConsultaComponent],
  templateUrl: './unidades.component.html',
})
export class UnidadesComponent implements OnInit {
  private readonly unidades = inject(UnidadesService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly consulta = viewChild<ConsultaComponent<Unidade>>(ConsultaComponent);

  protected readonly clienteAtivo = computed(() => this.auth.me()?.clienteAtivo ?? null);
  /** Token restrito a uma unidade só lê (contrato 4). */
  private readonly gestor = computed(() => temPerfilMinimo(this.auth.perfil(), 'AdminCliente'));
  protected readonly podeEditar = computed(() => this.gestor() && !this.auth.restritoAUnidade());
  /** Gestor restrito vê o botão desabilitado, com o motivo. */
  protected readonly bloqueado = computed(() => this.gestor() && this.auth.restritoAUnidade());
  protected readonly aviso = AVISO_RESTRITO_A_UNIDADE;
  /** A consulta só nasce depois dos distritos, que alimentam o filtro. */
  protected readonly filtros = signal<FiltroSelect[] | null>(null);
  protected readonly buscar = (p: ParametrosListagem) => this.unidades.listar(p);

  protected readonly colunas: Coluna<Unidade>[] = [
    { titulo: 'Unidade', texto: (u) => u.nome },
    { titulo: 'INEP', texto: (u) => u.codigoInep ?? '—' },
    { titulo: 'Distrito', texto: (u) => u.distrito ?? '—' },
    { titulo: 'Situação', texto: (u) => TEXTO_SITUACAO(u.ativo), pill: (u) => PILL_SITUACAO(u.ativo) },
  ];

  protected readonly acoes: AcaoLinha<Unidade>[] = [
    {
      rotulo: () => (this.podeEditar() ? 'Editar' : 'Ver'),
      executar: (u) => void this.router.navigate(['/admin/unidades', u.id]),
    },
    {
      rotulo: (u) => (u.ativo ? 'Desativar' : 'Reativar'),
      executar: (u) => void this.alternar(u),
      visivel: () => this.podeEditar(),
    },
  ];

  ngOnInit(): void {
    if (!this.clienteAtivo()) return;
    const montar = (distritos: string[]) =>
      this.filtros.set([
        {
          nome: 'distrito',
          rotulo: 'Distrito',
          opcoes: [{ valor: '', rotulo: 'Todos' }, ...distritos.map((d) => ({ valor: d, rotulo: d }))],
        },
        FILTRO_SITUACAO,
      ]);
    this.unidades.distritos().subscribe({ next: montar, error: () => montar([]) });
  }

  private async alternar(unidade: Unidade): Promise<void> {
    if (unidade.ativo) {
      const ok = await this.dialogos.confirmar('Desativar unidade', `${unidade.nome} sai das listas ativas.`, 'Desativar', true);
      if (!ok) return;
    }
    const { nome, codigoInep, distrito } = unidade;
    const operacao: Observable<unknown> = unidade.ativo
      ? this.unidades.desativar(unidade.id)
      : this.unidades.atualizar(unidade.id, { nome, codigoInep, distrito, ativo: true });
    operacao.subscribe(() => {
      this.toast.sucesso(unidade.ativo ? 'Unidade desativada.' : 'Unidade reativada.');
      this.consulta()?.recarregar();
    });
  }
}
