import { AbstractControl, FormGroup } from '@angular/forms';
import { Problema } from '../models/problema.model';

const MENSAGENS: Record<string, (p: Record<string, number>) => string> = {
  required: () => 'Campo obrigatório.',
  email: () => 'E-mail inválido.',
  minlength: (p) => `Informe ao menos ${p['requiredLength']} caracteres.`,
  maxlength: (p) => `Informe no máximo ${p['requiredLength']} caracteres.`,
  min: (p) => `O mínimo é ${p['min']}.`,
  max: (p) => `O máximo é ${p['max']}.`,
  pattern: () => 'Formato inválido.',
  cor: () => 'Use o formato #RRGGBB.',
  contraste: () => 'Contraste com texto branco abaixo de 4,5:1.',
  politicaSenha: () => 'Use 10 a 128 caracteres, com maiúscula, minúscula e número.',
  diferente: () => 'As senhas não conferem.',
  igualAtual: () => 'A nova senha deve ser diferente da atual.',
};

/** Primeira mensagem de erro de um controle tocado; vazio se não há o que mostrar. */
export function mensagemErro(controle: AbstractControl | null): string {
  if (!controle?.errors || !controle.touched) return '';
  const [chave, valor] = Object.entries(controle.errors)[0];
  // Erros que já vêm com o texto: do servidor ou de um validador próprio.
  if (chave === 'servidor' || chave === 'mensagem') return valor as string;
  return MENSAGENS[chave]?.(valor as Record<string, number>) ?? 'Valor inválido.';
}

/**
 * Distribui `errors` do ProblemDetails pelos controles (chave `a.b` = grupo
 * aninhado; `a[2].b` = item de `FormArray`). Devolve as mensagens sem controle correspondente.
 */
export function aplicarErrosServidor(form: FormGroup, problema: Problema): string[] {
  const sobras: string[] = [];
  for (const [campo, mensagens] of Object.entries(problema.errors ?? {})) {
    const controle = form.get(campo.replace(/\[(\d+)\]/g, '.$1'));
    // Erro num grupo não tem onde aparecer no template: vai para o aviso do formulário.
    if (controle && controle.enabled && !(controle instanceof FormGroup)) {
      controle.setErrors({ servidor: mensagens.join(' ') });
      controle.markAsTouched();
    } else {
      sobras.push(...mensagens);
    }
  }
  return sobras;
}
