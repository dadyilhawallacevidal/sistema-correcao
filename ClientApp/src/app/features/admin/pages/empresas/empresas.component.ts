import { Observable } from 'rxjs';
import { Component, computed, inject, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '@core/services/auth.service';
import { AbasComponent } from '@shared/components/abas';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, Coluna, FILTRO_SITUACAO } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { Empresa } from '../../models/admin.model';
import { ABAS_EMPRESAS, PILL_SITUACAO, TEXTO_SITUACAO } from '../../models/admin.page';
import { EmpresasService } from '../../services/admin.services';

@Component({
  selector: 'app-empresas-page',
  imports: [RouterLink, PageHeaderComponent, AbasComponent, ConsultaComponent],
  templateUrl: './empresas.component.html',
})
export class EmpresasComponent {
  private readonly empresas = inject(EmpresasService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly consulta = viewChild.required<ConsultaComponent<Empresa>>(ConsultaComponent);

  protected readonly abas = ABAS_EMPRESAS;
  protected readonly filtros = [FILTRO_SITUACAO];
  /** Só o administrador da plataforma cria e desativa empresas. */
  protected readonly plataforma = computed(() => this.auth.perfil() === 'AdminGeral');
  protected readonly buscar = (p: ParametrosListagem) => this.empresas.listar(p);

  protected readonly colunas: Coluna<Empresa>[] = [
    {
      titulo: 'Empresa',
      texto: (e) => e.nome,
      detalhe: (e) => e.slug,
      marca: (e) => ({ nome: e.nome, logoUrl: e.logoUrl, cor: e.tema?.corPrimaria }),
    },
    { titulo: 'Domínio', texto: (e) => e.dominio ?? '—' },
    { titulo: 'Clientes', texto: (e) => String(e.quantidadeClientes) },
    { titulo: 'Situação', texto: (e) => TEXTO_SITUACAO(e.ativo), pill: (e) => PILL_SITUACAO(e.ativo) },
  ];

  protected readonly acoes: AcaoLinha<Empresa>[] = [
    { rotulo: 'Editar', executar: (e) => void this.router.navigate(['/admin/empresas', e.id]) },
    {
      rotulo: (e) => (e.ativo ? 'Desativar' : 'Reativar'),
      executar: (e) => void this.alternar(e),
      visivel: () => this.plataforma(),
    },
  ];

  private async alternar(empresa: Empresa): Promise<void> {
    if (empresa.ativo) {
      const ok = await this.dialogos.confirmar(
        'Desativar empresa',
        `Os usuários e clientes de ${empresa.nome} deixam de conseguir entrar.`,
        'Desativar',
        true,
      );
      if (!ok) return;
    }
    const { nome, dominio, emailRemetente, tema } = empresa;
    const operacao: Observable<unknown> = empresa.ativo
      ? this.empresas.desativar(empresa.id)
      : this.empresas.atualizar(empresa.id, { nome, dominio, emailRemetente, tema, ativo: true });
    operacao.subscribe(() => {
      this.toast.sucesso(empresa.ativo ? 'Empresa desativada.' : 'Empresa reativada.');
      this.consulta().recarregar();
    });
  }
}
