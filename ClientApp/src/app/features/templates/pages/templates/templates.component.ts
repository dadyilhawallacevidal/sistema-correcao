import { Component, inject, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, Coluna, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { classeEstado, opcoesEstado, rotuloEstado } from '@shared/utils/estados';
import { CargaInicialComponent } from '../../components/carga-inicial/carga-inicial.component';
import { Template } from '../../models/templates.model';
import { TemplatesService } from '../../services/templates.service';
import { usarPodeEditar } from '../../utils/permissao';
import { ROTULO_TIPO, TIPOS } from '../../utils/rotulos';

@Component({
  selector: 'app-templates-page',
  imports: [RouterLink, PageHeaderComponent, ConsultaComponent, CargaInicialComponent],
  templateUrl: './templates.component.html',
})
export class TemplatesComponent {
  private readonly templates = inject(TemplatesService);
  private readonly router = inject(Router);
  private readonly consulta = viewChild.required<ConsultaComponent<Template>>(ConsultaComponent);

  protected readonly podeEditar = usarPodeEditar();
  protected readonly buscar = (p: ParametrosListagem) => this.templates.listar(p);

  protected readonly filtros: FiltroSelect[] = [
    { nome: 'tipo', rotulo: 'Tipo', opcoes: [{ valor: '', rotulo: 'Todos' }, ...TIPOS] },
    { nome: 'situacao', rotulo: 'Situação', opcoes: opcoesEstado('template', 'Todas') },
    {
      nome: 'qtdAlternativas',
      rotulo: 'Alternativas',
      opcoes: [
        { valor: '', rotulo: 'Todas' },
        ...[2, 3, 4, 5].map((n) => ({ valor: String(n), rotulo: String(n) })),
      ],
    },
  ];

  protected readonly colunas: Coluna<Template>[] = [
    { titulo: 'Código do QR', texto: (t) => String(t.codigoQr), ordenar: 'codigoQr', num: true },
    { titulo: 'Nome', texto: (t) => t.nome, ordenar: 'nome' },
    { titulo: 'Tipo', texto: (t) => ROTULO_TIPO[t.tipo] },
    { titulo: 'Questões', texto: (t) => String(t.qtdQuestoes), num: true },
    { titulo: 'Alternativas', texto: (t) => String(t.qtdAlternativas), num: true },
    {
      titulo: 'Situação',
      texto: (t) => rotuloEstado('template', t.situacao),
      pill: (t) => classeEstado('template', t.situacao),
    },
    {
      titulo: 'Layout publicado',
      texto: (t) => (t.versaoLayoutPublicada ? `v${t.versaoLayoutPublicada}` : '—'),
      detalhe: (t) => (t.temMaster ? 'Com master' : 'Sem master'),
    },
    /* No piloto todo template é do cliente (contrato 1.2). */
    { titulo: 'Escopo', texto: () => 'Cliente' },
  ];

  protected readonly acoes: AcaoLinha<Template>[] = [
    { rotulo: 'Abrir', executar: (t) => void this.router.navigate(['/templates', t.id]) },
    {
      rotulo: 'Editar',
      visivel: () => this.podeEditar(),
      executar: (t) => void this.router.navigate(['/templates', t.id, 'editar']),
    },
  ];

  protected recarregar(): void {
    this.consulta().recarregar();
  }
}
