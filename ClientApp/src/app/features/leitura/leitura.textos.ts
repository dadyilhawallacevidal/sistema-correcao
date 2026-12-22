/* Rótulos de tela do módulo de leitura. */
import { formatarPercentual } from '@shared/utils/formatar';
import {
  Cartao,
  ContadoresLote,
  EstadoCartao,
  MotivoAlerta,
  QuestaoCartao,
  RespostaEfetiva,
  TipoAlerta,
} from './models/leitura.model';

export const NOME_TIPO_ALERTA: Record<TipoAlerta, string> = {
  QrIlegivel: 'QR ilegível',
  AlunoDesconhecido: 'Aluno desconhecido',
  Duplicado: 'Duplicado',
  TemplateIncompativel: 'Template incompatível',
};

export const NOME_MOTIVO: Record<MotivoAlerta, string> = {
  naoDecodificado: 'QR não decodificado',
  formatoInvalido: 'QR em formato inválido',
  simuladoDesconhecido: 'Simulado do QR não existe',
  matriculaInexistente: 'Matrícula não cadastrada',
  templateDesconhecido: 'Template do QR não existe',
  diferenteDaProva: 'Template diferente do da prova',
  tipoNaoSuportado: 'Tipo de cartão não suportado',
  simuladoDiferenteDoLote: 'Simulado diferente do lote',
  simuladoForaDeAplicacao: 'Simulado fora de aplicação',
  cartaoJaRecebido: 'Já há um cartão deste aluno',
};

/** Com estes motivos não há como vincular: só descartar (contrato, item 62). */
export const MOTIVOS_SO_DESCARTE: MotivoAlerta[] = ['diferenteDaProva', 'tipoNaoSuportado'];

const NOME_FLAG: Record<string, string> = {
  ausente: 'Ausente',
  deficiente: 'Deficiente',
  abandono: 'Abandono',
  transferido: 'Transferido',
  presenteNaoRespondeu: 'Presente e não respondeu',
  laudadoRealizou: 'Laudado que realizou',
  laudadoNaoRealizou: 'Laudado que não realizou',
};

export const nomeFlag = (nome: string) => NOME_FLAG[nome] ?? nome;

export function textoResposta(resposta: RespostaEfetiva, letra: string | null): string {
  if (resposta === 'Letra') return letra ?? '—';
  return { Branco: 'Em branco', Multipla: 'Múltipla', Pendente: 'Pendente' }[resposta];
}

export function textoPendencias(c: Pick<Cartao, 'questoesPendentes' | 'flagsPendentes'>): string {
  const partes: string[] = [];
  if (c.questoesPendentes.length)
    partes.push(`Questão ${c.questoesPendentes.join(', ')}`);
  if (c.flagsPendentes.length)
    partes.push(`Quadro: ${c.flagsPendentes.map(nomeFlag).join(', ')}`);
  return partes.join(' · ') || '—';
}

export const nomeDoAluno = (c: Pick<Cartao, 'alunoNome'>) => c.alunoNome ?? 'Não identificado';

/** "24 lidos · 2 em revisão · 1 duplicado"; estados zerados não aparecem. */
export function resumoContadores(c: Partial<ContadoresLote>): string {
  const partes: [number, string, string][] = [
    [(c.lido ?? 0) + (c.revisado ?? 0), 'lido', 'lidos'],
    [c.requerRevisao ?? 0, 'em revisão', 'em revisão'],
    [c.naoIdentificado ?? 0, 'não identificado', 'não identificados'],
    [c.duplicado ?? 0, 'duplicado', 'duplicados'],
    [c.erro ?? 0, 'erro', 'erros'],
    [c.descartado ?? 0, 'descartado', 'descartados'],
    [(c.recebido ?? 0) + (c.processando ?? 0), 'na fila', 'na fila'],
  ];
  return (
    partes
      .filter(([n]) => n > 0)
      .map(([n, um, varios]) => `${n} ${n === 1 ? um : varios}`)
      .join(' · ') || '—'
  );
}

/* Padrões do motor: só citados quando o template não tem calibração própria. */
const LIMIAR_DUVIDOSO = 0.45;
const LIMIAR_MARCADA = 0.65;
const RAZAO_RASURA = 0.85;

/** Explica, pelos preenchimentos, por que a questão foi lida assim. */
export function explicarRegra(q: QuestaoCartao, versaoCalibracao: number): string[] {
  const pct = (v: number) => formatarPercentual(v);
  const padrao = (texto: string) => (versaoCalibracao === 0 ? ` (padrão: ${texto})` : '');
  const maior = q.marcas.reduce<QuestaoCartao['marcas'][number] | null>(
    (m, x) => (!m || x.preenchimento > m.preenchimento ? x : m),
    null,
  );
  const frases: string[] = [];
  for (const m of q.marcas.filter((x) => x.duvidosa)) {
    frases.push(
      `Marca duvidosa: ${m.letra} com ${pct(m.preenchimento)}, entre o limiar de branco e o de marcação` +
        `${padrao(`${pct(LIMIAR_DUVIDOSO)} a ${pct(LIMIAR_MARCADA)}`)}.`,
    );
  }
  for (const m of q.marcas.filter((x) => x.rasura)) {
    const razao = maior?.preenchimento ? m.preenchimento / maior.preenchimento : 0;
    frases.push(
      `Rasura relativa: ${m.letra} tem ${pct(razao)} do preenchimento de ${maior?.letra} e foi ` +
        `descartada${padrao(`até ${pct(RAZAO_RASURA)}`)}.`,
    );
  }
  const validas = q.marcas.filter((m) => m.marcada && !m.rasura);
  if (validas.length > 1) {
    frases.push(
      `Dupla marcação: ${validas.map((m) => `${m.letra} (${pct(m.preenchimento)})`).join(' e ')} ` +
        `contam como marcadas.`,
    );
  }
  for (const m of q.marcas.filter((x) => x.foraDaBolha)) {
    frases.push(`Há marca fora da bolha ${m.letra}.`);
  }
  if (frases.length) return frases;
  return validas.length
    ? [`Uma só bolha marcada: ${validas[0].letra} (${pct(validas[0].preenchimento)}).`]
    : ['Nenhuma bolha atingiu o limiar de marcação.'];
}

/** Estados em que as respostas podem ser corrigidas (contrato, item 59). */
export const EDITAVEIS: EstadoCartao[] = ['RequerRevisao', 'Lido', 'Revisado'];
