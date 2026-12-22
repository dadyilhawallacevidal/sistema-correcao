import { Observable } from 'rxjs';
import { Component, computed, inject, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AVISO_RESTRITO_A_UNIDADE, NOME_PERFIL, ORDEM_PERFIL, Perfil } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, Coluna, FILTRO_SITUACAO, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { Usuario } from '../../models/admin.model';
import { PILL_SITUACAO, TEXTO_SITUACAO } from '../../models/admin.page';
import { UsuariosService } from '../../services/admin.services';

@Component({
  selector: 'app-usuarios-page',
  imports: [RouterLink, PageHeaderComponent, ConsultaComponent],
  templateUrl: './usuarios.component.html',
})
export class UsuariosComponent {
  private readonly usuarios = inject(UsuariosService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly consulta = viewChild.required<ConsultaComponent<Usuario>>(ConsultaComponent);
  private readonly data = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' });
  private readonly euId = computed(() => this.auth.me()?.usuario.id);

  protected readonly restrito = this.auth.restritoAUnidade;
  protected readonly aviso = AVISO_RESTRITO_A_UNIDADE;

  protected readonly filtros: FiltroSelect[] = [
    {
      nome: 'perfil',
      rotulo: 'Perfil',
      opcoes: [
        { valor: '', rotulo: 'Todos' },
        ...(Object.keys(NOME_PERFIL) as Perfil[])
          .filter((p) => ORDEM_PERFIL[p] <= ORDEM_PERFIL[this.auth.perfil() ?? 'Leitor'])
          .map((p) => ({ valor: p, rotulo: NOME_PERFIL[p] })),
      ],
    },
    FILTRO_SITUACAO,
  ];
  protected readonly buscar = (p: ParametrosListagem) => this.usuarios.listar(p);

  protected readonly colunas: Coluna<Usuario>[] = [
    { titulo: 'Usuário', texto: (u) => u.nome, detalhe: (u) => u.email, marca: (u) => ({ nome: u.nome }) },
    { titulo: 'Perfil', texto: (u) => NOME_PERFIL[u.perfil], pill: () => 'pill-brand' },
    { titulo: 'Clientes', texto: (u) => String(u.quantidadeVinculos ?? 0) },
    {
      titulo: 'Último acesso',
      texto: (u) => (u.ultimoAcessoEm ? this.data.format(new Date(u.ultimoAcessoEm)) : 'nunca'),
    },
    {
      titulo: 'Situação',
      texto: (u) => (u.ativo && u.trocaSenhaObrigatoria ? 'Senha temporária' : TEXTO_SITUACAO(u.ativo)),
      pill: (u) => (u.ativo && u.trocaSenhaObrigatoria ? 'pill-warning' : PILL_SITUACAO(u.ativo)),
    },
  ];

  protected readonly acoes: AcaoLinha<Usuario>[] = [
    {
      rotulo: () => (this.restrito() ? 'Ver' : 'Editar'),
      executar: (u) => void this.router.navigate(['/admin/usuarios', u.id]),
    },
    {
      rotulo: 'Redefinir senha',
      executar: (u) => void this.redefinir(u),
      visivel: (u) => !this.restrito() && u.id !== this.euId(),
    },
    {
      rotulo: (u) => (u.ativo ? 'Desativar' : 'Reativar'),
      executar: (u) => void this.alternar(u),
      visivel: (u) => !this.restrito() && u.id !== this.euId(),
    },
  ];

  private async redefinir(usuario: Usuario): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Redefinir senha',
      `As sessões de ${usuario.nome} serão encerradas e uma senha temporária será gerada.`,
      'Redefinir',
    );
    if (!ok) return;
    this.usuarios.redefinirSenha(usuario.id).subscribe((r) => {
      void this.dialogos.senhaTemporaria(usuario.email, r.senhaTemporaria);
      this.consulta().recarregar();
    });
  }

  private async alternar(usuario: Usuario): Promise<void> {
    if (usuario.ativo) {
      const ok = await this.dialogos.confirmar(
        'Desativar usuário',
        `${usuario.nome} perde o acesso e as sessões são encerradas.`,
        'Desativar',
        true,
      );
      if (!ok) return;
    }
    const { nome, email, perfil } = usuario;
    const operacao: Observable<unknown> = usuario.ativo
      ? this.usuarios.desativar(usuario.id)
      : this.usuarios.atualizar(usuario.id, { nome, email, perfil, ativo: true });
    operacao.subscribe(() => {
      this.toast.sucesso(usuario.ativo ? 'Usuário desativado.' : 'Usuário reativado.');
      this.consulta().recarregar();
    });
  }
}
