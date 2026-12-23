import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Aba, AbasComponent } from '@shared/components/abas';
import { EstadoComponent } from '@shared/components/estado';
import { PageHeaderComponent } from '@shared/components/page-header';
import { CalibracaoAbaComponent } from '../../components/calibracao-aba/calibracao-aba.component';
import { LayoutAbaComponent } from '../../components/layout-aba/layout-aba.component';
import { SituacaoAbaComponent } from '../../components/situacao-aba/situacao-aba.component';
import { TemplateDetalhe } from '../../models/templates.model';
import { TemplatesService } from '../../services/templates.service';
import { usarPodeEditar } from '../../utils/permissao';
import { ROTULO_TIPO } from '../../utils/rotulos';

@Component({
  selector: 'app-template-detalhe-page',
  imports: [
    RouterLink,
    PageHeaderComponent,
    EstadoComponent,
    AbasComponent,
    LayoutAbaComponent,
    CalibracaoAbaComponent,
    SituacaoAbaComponent,
  ],
  templateUrl: './template-detalhe.component.html',
})
export class TemplateDetalheComponent {
  readonly id = input.required<string>();
  /** Query `aba`: `calibracao`, `situacao`; vazio = layout. */
  readonly aba = input<string>();

  private readonly templates = inject(TemplatesService);

  protected readonly podeEditar = usarPodeEditar();
  protected readonly template = signal<TemplateDetalhe | null>(null);
  protected readonly titulo = computed(() => {
    const t = this.template();
    return t ? `${t.codigoQr} · ${t.nome}` : 'Template de cartão';
  });
  protected readonly descricao = computed(() => {
    const t = this.template();
    return t
      ? `${ROTULO_TIPO[t.tipo]} · ${t.qtdQuestoes} questões · ${t.qtdAlternativas} alternativas · .txt ${t.versaoTxt ?? '1.2'} · ${t.origemMaster === 'Desenho' ? 'cartão desenhado · ' : ''}escopo cliente`
      : '';
  });
  protected readonly abas = computed<Aba[]>(() => {
    const rota = `/templates/${this.id()}`;
    return [
      { rotulo: 'Layout', rota },
      { rotulo: 'Calibração', rota, query: { aba: 'calibracao' } },
      { rotulo: 'Situação', rota, query: { aba: 'situacao' } },
    ];
  });

  constructor() {
    effect(() => {
      this.id();
      untracked(() => {
        this.template.set(null);
        this.carregar();
      });
    });
  }

  protected carregar(): void {
    this.templates.detalhar(this.id()).subscribe((t) => this.template.set(t));
  }
}
