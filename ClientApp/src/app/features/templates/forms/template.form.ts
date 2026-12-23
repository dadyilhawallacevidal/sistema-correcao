import { AbstractControl, FormControl, FormGroup, ValidatorFn, Validators } from '@angular/forms';
import {
  OrigemMaster,
  TemplateDetalhe,
  TemplatePayload,
  TipoTemplate,
  VersaoTxt,
} from '../models/templates.model';
import { CODIGO_MAXIMO, FLAGS_MAXIMO, perfilDaVersao } from '../utils/perfil';
import { inteiroEntre } from './validadores';

type TemplateControls = {
  tipo: FormControl<TipoTemplate>;
  codigoQr: FormControl<number | null>;
  nome: FormControl<string>;
  qtdQuestoes: FormControl<number | null>;
  qtdAlternativas: FormControl<number | null>;
  versaoTxt: FormControl<VersaoTxt | null>;
  origemMaster: FormControl<OrigemMaster>;
  /** Vazio = padrão da versão do .txt. */
  qtdFlags: FormControl<number | null>;
  qtdCodigoDeficiencia: FormControl<number | null>;
};

export const ERRO_DESENHO =
  'O desenho vale só para templates de prova com versão do .txt de 1.0 a 1.4.';

/** Faixa do contrato; sem valor vale o padrão da versão. */
const opcionalEntre = (minimo: number, maximo: number): ValidatorFn[] =>
  inteiroEntre(minimo, maximo).filter((v) => v !== Validators.required);

export class TemplateForm extends FormGroup<TemplateControls> {
  /** Template já gravado: a origem escolhida não altera as quantidades. */
  private existente = false;
  /** Publicado ou em uso: só o nome (e a origem, fora de uso) muda. */
  private travado = false;

  constructor() {
    super({
      tipo: new FormControl<TipoTemplate>('Prova', { nonNullable: true }),
      codigoQr: new FormControl<number | null>(null, inteiroEntre(1, 99999)),
      nome: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.minLength(3), Validators.maxLength(100)],
      }),
      qtdQuestoes: new FormControl<number | null>(null, inteiroEntre(1, 200)),
      qtdAlternativas: new FormControl<number | null>(4, inteiroEntre(2, 10)),
      versaoTxt: new FormControl<VersaoTxt | null>(null),
      origemMaster: new FormControl<OrigemMaster>('Arquivo', { nonNullable: true }),
      qtdFlags: new FormControl<number | null>(null, opcionalEntre(0, FLAGS_MAXIMO)),
      qtdCodigoDeficiencia: new FormControl<number | null>(null),
    });
    const c = this.controls;
    c.origemMaster.addValidators((controle) => this.desenhoPossivel(controle));
    c.qtdCodigoDeficiencia.addValidators([
      ...opcionalEntre(0, CODIGO_MAXIMO),
      (controle) => this.linhasCompletas(controle),
    ]);
    c.origemMaster.valueChanges.subscribe((origem) => this.aoMudarOrigem(origem));
    c.tipo.valueChanges.subscribe(() => c.origemMaster.updateValueAndValidity());
    c.versaoTxt.valueChanges.subscribe(() => this.aoMudarVersao());
  }

  /** Após a primeira publicação ou com o template em uso, o cadastro do cartão é bloqueado. */
  carregar(t: TemplateDetalhe): void {
    this.existente = true;
    this.travado = t.emUso || !!t.layoutPublicado;
    this.patchValue({
      tipo: t.tipo,
      codigoQr: t.codigoQr,
      nome: t.nome,
      qtdQuestoes: t.qtdQuestoes,
      qtdAlternativas: t.qtdAlternativas,
      versaoTxt: t.versaoTxt,
      origemMaster: t.origemMaster,
      qtdFlags: t.qtdFlags,
      qtdCodigoDeficiencia: t.qtdCodigoDeficiencia,
    });
    if (this.travado) {
      for (const [nome, controle] of Object.entries(this.controls)) {
        // A origem só trava com o template em uso (api-desenho.md).
        if (nome !== 'nome' && (nome !== 'origemMaster' || t.emUso)) controle.disable();
      }
    }
  }

  get payload(): TemplatePayload {
    const v = this.getRawValue();
    const comPerfil = !!perfilDaVersao(v.versaoTxt);
    return {
      tipo: v.tipo,
      codigoQr: v.codigoQr!,
      nome: v.nome.trim(),
      qtdQuestoes: v.qtdQuestoes!,
      qtdAlternativas: v.qtdAlternativas!,
      versaoTxt: v.versaoTxt,
      origemMaster: v.origemMaster,
      qtdFlags: comPerfil ? v.qtdFlags : null,
      qtdCodigoDeficiencia: comPerfil ? v.qtdCodigoDeficiencia : null,
    };
  }

  /** Num template novo desenhado, o cartão começa sem código de deficiência. */
  private aoMudarOrigem(origem: OrigemMaster): void {
    const codigo = this.controls.qtdCodigoDeficiencia;
    if (this.existente || codigo.dirty) return;
    codigo.setValue(origem === 'Desenho' && perfilDaVersao(this.versao) ? 0 : null);
  }

  /** Quantidades não digitadas voltam ao padrão da versão escolhida. */
  private aoMudarVersao(): void {
    const { origemMaster, qtdFlags, qtdCodigoDeficiencia } = this.controls;
    if (!this.travado) {
      const comPerfil = !!perfilDaVersao(this.versao);
      for (const controle of [qtdFlags, qtdCodigoDeficiencia]) {
        if (!comPerfil || controle.pristine) controle.setValue(null);
        if (comPerfil) controle.enable();
        else controle.disable();
      }
      this.aoMudarOrigem(origemMaster.value);
    }
    origemMaster.updateValueAndValidity();
    qtdCodigoDeficiencia.updateValueAndValidity();
  }

  private get versao(): VersaoTxt | null {
    return this.controls.versaoTxt.value;
  }

  private desenhoPossivel(controle: AbstractControl) {
    const possivel = this.controls.tipo.value === 'Prova' && !!perfilDaVersao(this.versao);
    return controle.value !== 'Desenho' || possivel ? null : { mensagem: ERRO_DESENHO };
  }

  /** O motor só reconhece linhas completas do código. */
  private linhasCompletas(controle: AbstractControl) {
    const porLinha = perfilDaVersao(this.versao)?.porLinha;
    return !porLinha || !controle.value || controle.value % porLinha === 0
      ? null
      : { mensagem: `Use múltiplos de ${porLinha} (linhas completas).` };
  }
}
