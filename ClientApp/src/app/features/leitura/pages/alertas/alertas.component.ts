import { Component, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { Aba, AbasComponent } from '@shared/components/abas';
import { AvisoComponent } from '@shared/components/aviso';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, Coluna, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { classeEstado, opcoesEstado, rotuloEstado } from '@shared/utils/estados';
import { formatarDataHora } from '@shared/utils/formatar';
import { FiltroLeituraComponent } from '../../components/filtro-leitura.component';
import { MOTIVOS_SO_DESCARTE, NOME_MOTIVO, NOME_TIPO_ALERTA } from '../../leitura.textos';
import { Alerta, ResumoAlertas, TipoAlerta } from '../../models/leitura.model';
import { AlertasService, CartoesService } from '../../services/leitura.services';

@Component({
  selector: 'app-alertas-page',
  imports: [
    RouterLink,
    PageHeaderComponent,
    AbasComponent,
    AvisoComponent,
    ConsultaComponent,
    FiltroLeituraComponent,
  ],
  templateUrl: './alertas.component.html',
  // O contrato não tem `busca` em `/alertas` (item 66) e a consulta sempre a desenha.
  styles: `
    :host ::ng-deep .campo.busca {
      display: none;
    }
  `,
})
export class AlertasComponent {
  readonly tipo = input<TipoAlerta>();
  readonly simuladoId = input<string>();
  readonly loteId = input<string>();

  private readonly alertas = inject(AlertasService);
  private readonly cartoes = inject(CartoesService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly consulta = viewChild<ConsultaComponent<Alerta>>(ConsultaComponent);

  protected readonly resumo = signal<ResumoAlertas | null>(null);
  protected readonly abas = computed<Aba[]>(() => {
    const r = this.resumo();
    const fixos: Record<string, string> = {};
    if (this.simuladoId()) fixos['simuladoId'] = this.simuladoId()!;
    if (this.loteId()) fixos['loteId'] = this.loteId()!;
    const aba = (rotulo: string, contador: number | undefined, tipo?: TipoAlerta): Aba => ({
      rotulo,
      contador,
      rota: '/leitura/alertas',
      query: tipo ? { ...fixos, tipo } : fixos,
    });
    return [
      aba(
        'Todos',
        r ? r.qrIlegivel + r.alunoDesconhecido + r.duplicado + r.templateIncompativel : undefined,
      ),
      aba(NOME_TIPO_ALERTA.QrIlegivel, r?.qrIlegivel, 'QrIlegivel'),
      aba(NOME_TIPO_ALERTA.AlunoDesconhecido, r?.alunoDesconhecido, 'AlunoDesconhecido'),
      aba(NOME_TIPO_ALERTA.Duplicado, r?.duplicado, 'Duplicado'),
      aba(NOME_TIPO_ALERTA.TemplateIncompativel, r?.templateIncompativel, 'TemplateIncompativel'),
    ];
  });

  protected readonly buscar = (p: ParametrosListagem) =>
    this.alertas.listar({
      ...p,
      tipo: this.tipo(),
      simuladoId: this.simuladoId(),
      loteId: this.loteId(),
    });
  protected readonly filtros: FiltroSelect[] = [
    {
      nome: 'situacao',
      rotulo: 'Situação',
      // Sem "Todos": o servidor aplica `Aberto` quando o filtro não vem.
      opcoes: opcoesEstado('alerta').slice(1),
      valorInicial: 'Aberto',
    },
  ];
  protected readonly colunas: Coluna<Alerta>[] = [
    { titulo: 'Cartão', texto: (a) => `#${a.cartaoNumero}` },
    { titulo: 'Alerta', texto: (a) => NOME_TIPO_ALERTA[a.tipo], detalhe: (a) => NOME_MOTIVO[a.motivo] },
    { titulo: 'Matrícula lida', texto: (a) => a.matriculaLida ?? '—' },
    { titulo: 'Unidade', texto: (a) => a.unidadeNome ?? '—' },
    { titulo: 'Detectado em', texto: (a) => formatarDataHora(a.criadoEm) },
    {
      titulo: 'Situação',
      texto: (a) => rotuloEstado('alerta', a.situacao),
      pill: (a) => classeEstado('alerta', a.situacao),
    },
  ];

  protected readonly acoes: AcaoLinha<Alerta>[] = [
    {
      rotulo: (a) => (this.podeVincular(a) ? 'Vincular aluno' : 'Abrir cartão'),
      executar: (a) => this.abrir(a.cartaoId),
    },
    {
      rotulo: 'Ver cartão válido',
      executar: (a) => this.abrir(a.cartaoValidoId!),
      visivel: (a) => !!a.cartaoValidoId,
    },
    {
      rotulo: 'Tornar válido',
      executar: (a) => void this.tornarValido(a),
      visivel: (a) => a.situacao === 'Aberto' && a.tipo === 'Duplicado',
    },
    {
      rotulo: 'Reprocessar',
      executar: (a) => void this.reprocessar(a),
      visivel: (a) => a.situacao === 'Aberto',
    },
    {
      rotulo: 'Descartar',
      executar: (a) => void this.descartar(a),
      visivel: (a) => a.situacao === 'Aberto',
    },
  ];

  constructor() {
    effect(() => {
      this.tipo();
      this.simuladoId();
      this.loteId();
      untracked(() => {
        this.consulta()?.irPara(1);
        this.carregarResumo();
      });
    });
  }

  private podeVincular(a: Alerta): boolean {
    return a.situacao === 'Aberto' && a.tipo !== 'Duplicado' && !MOTIVOS_SO_DESCARTE.includes(a.motivo);
  }

  private carregarResumo(): void {
    this.alertas
      .resumo({ simuladoId: this.simuladoId(), loteId: this.loteId() })
      .subscribe((r) => this.resumo.set(r));
  }

  private abrir(cartaoId: string): void {
    void this.router.navigate(['/leitura/revisao', cartaoId]);
  }

  private async tornarValido(a: Alerta): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Tornar válido',
      `O cartão #${a.cartaoNumero} passa a valer no lugar do anterior, e o resultado é recalculado.`,
      'Tornar válido',
    );
    if (ok) {
      this.executar(this.cartoes.tornarValido(a.cartaoId, a.cartaoVersao), 'Cartão válido trocado.');
    }
  }

  private async reprocessar(a: Alerta): Promise<void> {
    const motivo = await this.dialogos.pedirTexto(
      'Reprocessar cartão',
      `O cartão #${a.cartaoNumero} será lido de novo.`,
    );
    if (motivo !== null) {
      this.executar(this.cartoes.reprocessar(a.cartaoId, motivo), 'Cartão enviado para releitura.');
    }
  }

  private async descartar(a: Alerta): Promise<void> {
    const motivo = await this.dialogos.pedirTexto(
      'Descartar cartão',
      `O cartão #${a.cartaoNumero} não será corrigido. A imagem é mantida.`,
      undefined,
      'Descartar',
      true,
    );
    if (motivo !== null) {
      this.executar(
        this.cartoes.descartar(a.cartaoId, { motivo, versao: a.cartaoVersao }),
        'Cartão descartado.',
      );
    }
  }

  /** Com sucesso ou conflito, a lista e as contagens são relidas. */
  private executar(operacao: Observable<unknown>, sucesso: string): void {
    const recarregar = () => {
      this.consulta()?.recarregar();
      this.carregarResumo();
    };
    operacao.subscribe({
      next: () => {
        this.toast.sucesso(sucesso);
        recarregar();
      },
      error: recarregar,
    });
  }
}
