import { Observable } from 'rxjs';
import { Component, inject, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AbasComponent } from '@shared/components/abas';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, Coluna, FILTRO_SITUACAO } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { Cliente } from '../../models/admin.model';
import { ABAS_EMPRESAS, PILL_SITUACAO, TEXTO_SITUACAO } from '../../models/admin.page';
import { ClientesService } from '../../services/admin.services';

@Component({
  selector: 'app-clientes-page',
  imports: [RouterLink, PageHeaderComponent, AbasComponent, ConsultaComponent],
  templateUrl: './clientes.component.html',
})
export class ClientesComponent {
  private readonly clientes = inject(ClientesService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly consulta = viewChild.required<ConsultaComponent<Cliente>>(ConsultaComponent);

  protected readonly abas = ABAS_EMPRESAS;
  protected readonly filtros = [FILTRO_SITUACAO];
  protected readonly buscar = (p: ParametrosListagem) => this.clientes.listar(p);

  protected readonly colunas: Coluna<Cliente>[] = [
    {
      titulo: 'Cliente',
      texto: (c) => c.nome,
      detalhe: (c) => c.slug,
      marca: (c) => ({ nome: c.nome, logoUrl: c.logoUrl, cor: c.temaEfetivo.corPrimaria }),
    },
    { titulo: 'Domínio de acesso', texto: (c) => c.dominio ?? '—' },
    { titulo: 'Tema', texto: (c) => (c.tema?.corPrimaria || c.tema?.corSecundaria ? 'Próprio' : 'Herdado') },
    { titulo: 'Situação', texto: (c) => TEXTO_SITUACAO(c.ativo), pill: (c) => PILL_SITUACAO(c.ativo) },
  ];

  protected readonly acoes: AcaoLinha<Cliente>[] = [
    { rotulo: 'Editar', executar: (c) => void this.router.navigate(['/admin/clientes', c.id]) },
    { rotulo: (c) => (c.ativo ? 'Desativar' : 'Reativar'), executar: (c) => void this.alternar(c) },
  ];

  private async alternar(cliente: Cliente): Promise<void> {
    if (cliente.ativo) {
      const ok = await this.dialogos.confirmar(
        'Desativar cliente',
        `${cliente.nome} deixa de poder ser escolhido. Os dados permanecem.`,
        'Desativar',
        true,
      );
      if (!ok) return;
    }
    const { empresaId, nome, slug, dominio, tema } = cliente;
    const operacao: Observable<unknown> = cliente.ativo
      ? this.clientes.desativar(cliente.id)
      : this.clientes.atualizar(cliente.id, {
          empresaId,
          nome,
          slug,
          dominio,
          tema: tema ?? { corPrimaria: null, corSecundaria: null },
          ativo: true,
        });
    operacao.subscribe(() => {
      this.toast.sucesso(cliente.ativo ? 'Cliente desativado.' : 'Cliente reativado.');
      this.consulta().recarregar();
    });
  }
}
