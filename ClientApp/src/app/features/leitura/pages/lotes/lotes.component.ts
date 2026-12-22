import { Component, effect, inject, input, untracked, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, Coluna, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { classeEstado, opcoesEstado, rotuloEstado } from '@shared/utils/estados';
import { formatarDataHora } from '@shared/utils/formatar';
import { FiltroLeituraComponent } from '../../components/filtro-leitura.component';
import { resumoContadores } from '../../leitura.textos';
import { Lote } from '../../models/leitura.model';
import { LotesService } from '../../services/leitura.services';

@Component({
  selector: 'app-lotes-page',
  imports: [RouterLink, PageHeaderComponent, ConsultaComponent, FiltroLeituraComponent],
  templateUrl: './lotes.component.html',
  // O contrato não tem `busca` em `/lotes` (item 51) e a consulta sempre a desenha.
  styles: `
    :host ::ng-deep .campo.busca {
      display: none;
    }
  `,
})
export class LotesComponent {
  readonly simuladoId = input<string>();

  private readonly lotes = inject(LotesService);
  private readonly router = inject(Router);
  private readonly consulta = viewChild<ConsultaComponent<Lote>>(ConsultaComponent);

  protected readonly buscar = (p: ParametrosListagem) =>
    this.lotes.listar({ ...p, simuladoId: this.simuladoId() });

  protected readonly filtros: FiltroSelect[] = [
    { nome: 'estado', rotulo: 'Estado', opcoes: opcoesEstado('lote') },
    { nome: 'de', rotulo: 'Enviado de', tipo: 'data', opcoes: [] },
    { nome: 'ate', rotulo: 'Até', tipo: 'data', opcoes: [] },
  ];

  protected readonly colunas: Coluna<Lote>[] = [
    { titulo: 'Lote', texto: (l) => l.codigo, detalhe: (l) => formatarDataHora(l.criadoEm), ordenar: 'criadoEm' },
    { titulo: 'Simulado', texto: (l) => l.simuladoNome ?? 'Pelo QR', detalhe: (l) => `Enviado por ${l.enviadoPor}` },
    { titulo: 'Páginas', texto: (l) => String(l.totalPaginas), num: true },
    {
      titulo: 'Estado',
      texto: (l) => rotuloEstado('lote', l.estado),
      pill: (l) => classeEstado('lote', l.estado),
    },
    { titulo: 'Cartões', texto: (l) => resumoContadores(l.contadores) },
  ];

  protected readonly acoes: AcaoLinha<Lote>[] = [
    { rotulo: 'Abrir', executar: (l) => void this.router.navigate(['/leitura/lotes', l.id]) },
  ];

  constructor() {
    effect(() => {
      this.simuladoId();
      untracked(() => this.consulta()?.irPara(1));
    });
  }
}
