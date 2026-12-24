import {
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, Subject, catchError, filter, switchMap, tap } from 'rxjs';
import { AcompanharJobComponent } from '@shared/components/acompanhar-job';
import { DialogoService } from '@shared/services/dialogo.service';
import { JobService } from '@shared/services/job.service';
import { ToastService } from '@shared/services/toast.service';
import {
  ExtrairLayoutAceito,
  LayoutDetalhe,
  LayoutResumo,
  TemplateDetalhe,
} from '../../models/templates.model';
import { TemplatesService } from '../../services/templates.service';
import { EditarNoSistemaComponent } from '../editar-no-sistema/editar-no-sistema.component';
import { DesenhoDoCartaoComponent } from '../desenho-do-cartao/desenho-do-cartao.component';
import { ExtracaoLayoutComponent } from '../extracao-layout/extracao-layout.component';
import { MasterEnvioComponent } from '../master-envio/master-envio.component';
import { PreviaLayoutComponent } from '../previa-layout/previa-layout.component';
import { VersoesLayoutComponent } from '../versoes-layout/versoes-layout.component';

/**
 * Versões e prévia do layout de um template, com o master e a extração (origem `Arquivo`)
 * ou o editor (origem `Desenho`), e o job da geração em andamento.
 */
@Component({
  selector: 'app-layout-aba',
  imports: [
    AcompanharJobComponent,
    DesenhoDoCartaoComponent,
    EditarNoSistemaComponent,
    MasterEnvioComponent,
    ExtracaoLayoutComponent,
    VersoesLayoutComponent,
    PreviaLayoutComponent,
  ],
  templateUrl: './layout-aba.component.html',
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }
  `,
})
export class LayoutAbaComponent implements OnInit {
  readonly template = input.required<TemplateDetalhe>();
  readonly podeEditar = input(false);
  /** Master trocado ou layout publicado/arquivado: o template precisa ser relido. */
  readonly alterado = output<void>();

  private readonly templates = inject(TemplatesService);
  private readonly jobs = inject(JobService);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly destruir = inject(DestroyRef);
  private readonly extracao = viewChild(ExtracaoLayoutComponent);

  protected readonly versoes = signal<LayoutResumo[] | null>(null);
  protected readonly selecionada = signal<number | null>(null);
  protected readonly detalhe = signal<LayoutDetalhe | null>(null);
  protected readonly previa = signal<Blob | null>(null);
  protected readonly jobId = signal<string | null>(null);
  protected readonly extraindo = computed(
    () => !!this.versoes()?.some((v) => v.situacao === 'Extraindo'),
  );
  protected readonly desenhado = computed(() => this.template().origemMaster === 'Desenho');

  /** Cartão de arquivo que pode passar para o editor (US1.3). */
  protected readonly editavelNoSistema = computed(() => {
    const t = this.template();
    return (
      this.podeEditar() &&
      t.tipo === 'Prova' &&
      t.origemMaster === 'Arquivo' &&
      t.temMaster &&
      !t.emUso &&
      !!this.versoes()?.some((v) => v.situacao !== 'Extraindo' && v.situacao !== 'Falhou')
    );
  });

  private readonly escolhas = new Subject<number>();

  ngOnInit(): void {
    // `switchMap`: a resposta de uma versão deixada para trás não sobrescreve a atual.
    this.escolhas
      .pipe(
        tap(() => {
          this.detalhe.set(null);
          this.previa.set(null);
        }),
        switchMap((versao) =>
          this.templates.layout(this.template().id, versao).pipe(
            tap((d) => this.detalhe.set(d)),
            filter((d) => d.situacao !== 'Extraindo' && d.situacao !== 'Falhou'),
            switchMap(() => this.templates.previa(this.template().id, versao)),
            catchError(() => EMPTY),
          ),
        ),
        takeUntilDestroyed(this.destruir),
      )
      .subscribe((imagem) => this.previa.set(imagem));
    this.carregar();
  }

  protected ver(versao: number): void {
    this.selecionada.set(versao);
    this.escolhas.next(versao);
  }

  protected iniciada(aceito: ExtrairLayoutAceito): void {
    this.jobId.set(aceito.jobId);
    this.carregar(aceito.versao);
  }

  protected terminou(): void {
    this.carregar(this.selecionada() ?? undefined);
  }

  protected async publicar(versao: number): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Publicar layout',
      `A versão ${versao} passa a valer para leituras e cartões novos; a publicada anterior é arquivada.`,
      'Publicar',
    );
    if (!ok) return;
    this.templates.publicarLayout(this.template().id, versao).subscribe(() => {
      this.toast.sucesso(`Versão ${versao} publicada.`);
      this.carregar(versao);
      this.alterado.emit();
    });
  }

  protected async arquivar(versao: number): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Arquivar versão',
      `A versão ${versao} deixa de poder ser publicada.`,
      'Arquivar',
      true,
    );
    if (!ok) return;
    this.templates.arquivarLayout(this.template().id, versao).subscribe(() => {
      this.toast.sucesso(`Versão ${versao} arquivada.`);
      this.carregar(versao);
      this.alterado.emit();
    });
  }

  protected reextrair(versao: number): void {
    this.templates
      .layout(this.template().id, versao)
      .subscribe((d) =>
        this.extracao()?.preencher(d.qr, `Nova extração: ${d.motivo}`.slice(0, 300)),
      );
  }

  private carregar(selecionar?: number): void {
    this.templates.layouts(this.template().id).subscribe((versoes) => {
      this.versoes.set(versoes);
      const alvo =
        versoes.find((v) => v.versao === selecionar) ??
        versoes.find((v) => v.situacao === 'Publicada') ??
        versoes.find((v) => v.situacao !== 'Falhou') ??
        versoes[0];
      if (alvo) this.ver(alvo.versao);
      if (this.extraindo() && !this.jobId()) this.retomar();
    });
  }

  /** Recarregou a página durante uma extração ou geração: volta a acompanhar o job. */
  private retomar(): void {
    const origem = this.versoes()?.find((v) => v.situacao === 'Extraindo')?.origem;
    const tipo = origem === 'Desenho' ? 'RenderizarDesenho' : 'ExtrairLayout';
    this.jobs
      .listar({ tipo, referenciaId: this.template().id, tamanho: 1 })
      .subscribe((pagina) => this.jobId.set(pagina.itens[0]?.id ?? null));
  }
}
