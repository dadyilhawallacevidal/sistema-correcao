import {
  AbstractControl,
  FormArray,
  FormControl,
  FormGroup,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { TemplateRef } from '@shared/models/referencias.model';
import { vazioNulo } from '@shared/utils/texto';
import { Letra, Prova, ProvaPayload, ProvaQuestao } from '../models/avaliacoes.model';
import { ItemImportado, ResumoGabarito, letrasDe, resumirGabarito } from '../utils/gabarito';

type QuestaoControls = {
  numero: FormControl<number>;
  gabarito: FormControl<Letra | null>;
  disciplina: FormControl<string>;
  assunto: FormControl<string>;
  peso: FormControl<number | null>;
  anulada: FormControl<boolean>;
};

export const validadoresDisciplina = [
  Validators.required,
  Validators.pattern(/\S/),
  Validators.maxLength(60),
];
export const validadoresAssunto = [Validators.maxLength(150)];
export const validadoresPeso = [Validators.min(0), Validators.max(100)];

export class QuestaoForm extends FormGroup<QuestaoControls> {
  constructor(numero: number) {
    super({
      numero: new FormControl(numero, { nonNullable: true }),
      gabarito: new FormControl<Letra | null>(null),
      disciplina: new FormControl('', { nonNullable: true, validators: validadoresDisciplina }),
      assunto: new FormControl('', { nonNullable: true, validators: validadoresAssunto }),
      peso: new FormControl<number | null>(null, validadoresPeso),
      anulada: new FormControl(false, { nonNullable: true }),
    });
  }

  carregar({ assunto, ...questao }: Partial<ProvaQuestao>): void {
    this.patchValue({ ...questao, ...(assunto === undefined ? {} : { assunto: assunto ?? '' }) });
  }

  get questao(): ProvaQuestao {
    const v = this.getRawValue();
    return {
      numero: v.numero,
      gabarito: v.gabarito,
      disciplina: v.disciplina.trim(),
      assunto: vazioNulo(v.assunto),
      peso: v.peso,
      anulada: v.anulada,
    };
  }
}

/** Contrato 1.3: todas as questões com peso ou nenhuma. */
function pesoEmTodasOuNenhuma(lista: AbstractControl): ValidationErrors | null {
  const pesos = (lista as FormArray<QuestaoForm>).controls.map((q) => q.controls.peso.value);
  const comPeso = pesos.filter((p) => p !== null).length;
  return comPeso && comPeso < pesos.length ? { pesoIncompleto: true } : null;
}

type ProvaControls = {
  qtdAlternativas: FormControl<number>;
  templateId: FormControl<string | null>;
  qtdQuestoes: FormControl<number>;
  questoes: FormArray<QuestaoForm>;
};

export type TemplateEscolhido = Pick<TemplateRef, 'id' | 'qtdQuestoes' | 'qtdAlternativas'>;

export class ProvaForm extends FormGroup<ProvaControls> {
  private alternativasDoTemplate: number | null = null;

  constructor() {
    super({
      qtdAlternativas: new FormControl(4, { nonNullable: true }),
      templateId: new FormControl<string | null>(null, [Validators.required]),
      qtdQuestoes: new FormControl(0, { nonNullable: true }),
      questoes: new FormArray<QuestaoForm>([], [pesoEmTodasOuNenhuma]),
    });
    this.controls.qtdAlternativas.valueChanges.subscribe((quantidade) => {
      // RN-24: o template precisa ter a mesma quantidade de respostas.
      if (this.alternativasDoTemplate && quantidade !== this.alternativasDoTemplate) {
        this.escolherTemplate(null);
      }
      this.descartarLetrasForaDaFaixa(quantidade);
    });
  }

  get letras(): Letra[] {
    return letrasDe(this.controls.qtdAlternativas.value);
  }

  get questoes(): QuestaoForm[] {
    return this.controls.questoes.controls;
  }

  /** `null` limpa o template sem apagar o que já foi digitado no gabarito. */
  escolherTemplate(template: TemplateEscolhido | null): void {
    if (!template) {
      this.alternativasDoTemplate = null;
      this.controls.templateId.setValue(null);
      this.controls.qtdQuestoes.setValue(0);
      return;
    }
    this.alternativasDoTemplate = template.qtdAlternativas;
    this.controls.templateId.setValue(template.id);
    this.controls.qtdQuestoes.setValue(template.qtdQuestoes);
    this.definirQuantidade(template.qtdQuestoes);
  }

  carregar(prova: Prova): void {
    this.alternativasDoTemplate = prova.qtdAlternativas;
    this.controls.qtdAlternativas.setValue(prova.qtdAlternativas);
    this.controls.templateId.setValue(prova.templateId);
    this.controls.qtdQuestoes.setValue(prova.qtdQuestoes);
    this.definirQuantidade(prova.qtdQuestoes);
    for (const questao of prova.questoes) this.questoes[questao.numero - 1]?.carregar(questao);
    this.markAsPristine();
  }

  aplicarImportacao(itens: ItemImportado[]): void {
    for (const item of itens) this.questoes[item.numero - 1]?.carregar(item);
    this.markAsDirty();
  }

  preencherDisciplina(de: number, ate: number, disciplina: string): void {
    for (const questao of this.questoes.slice(de - 1, ate)) {
      questao.controls.disciplina.setValue(disciplina);
    }
    this.markAsDirty();
  }

  get resumo(): ResumoGabarito {
    return resumirGabarito(this.questoes.map((q) => q.questao));
  }

  get payload(): ProvaPayload {
    return {
      templateId: this.controls.templateId.value!,
      qtdAlternativas: this.controls.qtdAlternativas.value,
      qtdQuestoes: this.controls.qtdQuestoes.value,
      questoes: this.questoes.map((q) => q.questao),
    };
  }

  private definirQuantidade(quantidade: number): void {
    const lista = this.controls.questoes;
    while (lista.length > quantidade) lista.removeAt(lista.length - 1);
    while (lista.length < quantidade) lista.push(new QuestaoForm(lista.length + 1));
  }

  private descartarLetrasForaDaFaixa(quantidade: number): void {
    const validas = letrasDe(quantidade);
    for (const questao of this.questoes) {
      const letra = questao.controls.gabarito.value;
      if (letra && !validas.includes(letra)) questao.controls.gabarito.setValue(null);
    }
  }
}
