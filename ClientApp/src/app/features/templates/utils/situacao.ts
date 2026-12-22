import { TemplateDetalhe } from '../models/templates.model';

export interface RegrasSituacao {
  podeAtivar: boolean;
  /** Por que não dá para ativar; vazio quando pode. */
  bloqueioAtivar: string;
  podeArquivar: boolean;
  bloqueioArquivar: string;
  avisos: string[];
}

/** RN-33 e contrato 2.5, para explicar na tela o que o servidor vai aceitar. */
export function regrasSituacao(t: TemplateDetalhe): RegrasSituacao {
  const bloqueioAtivar =
    t.situacao === 'Ativo'
      ? 'O template já está ativo.'
      : t.layoutPublicado
        ? ''
        : 'Publique uma versão de layout antes de ativar.';
  const bloqueioArquivar = t.situacao === 'Arquivado' ? 'O template já está arquivado.' : '';
  const avisos: string[] = [];
  if (t.emUso) {
    avisos.push(
      'Template em uso (ligado a prova ou com cartões): não é apagado, os dados do cadastro, o master e o layout em uso não mudam. Ajustes viram nova versão de layout.',
    );
  }
  if (t.situacao === 'Ativo') {
    avisos.push('Enquanto ativo, a única versão publicada do layout não pode ser arquivada.');
  }
  if (!t.temMaster) {
    avisos.push('Sem o PNG master o template lê cartões, mas não gera novos.');
  }
  return {
    podeAtivar: !bloqueioAtivar,
    bloqueioAtivar,
    podeArquivar: !bloqueioArquivar,
    bloqueioArquivar,
    avisos,
  };
}
