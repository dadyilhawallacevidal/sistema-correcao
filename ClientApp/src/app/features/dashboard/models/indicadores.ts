export interface Indicador {
  rotulo: string;
  valor: string;
  detalhe: string;
  tom?: 'warning' | 'danger';
  destaque?: boolean;
}

/** Dados fictícios do esboço: não há API de indicadores nesta fase. */
export const INDICADORES_PROVISORIOS: Indicador[] = [
  { rotulo: 'Cartões processados hoje', valor: '12.418', detalhe: '98,9% lidos sem revisão · 0,4 s por cartão', destaque: true },
  { rotulo: 'Simulados em andamento', valor: '3', detalhe: '1 em aplicação · 2 em correção' },
  { rotulo: 'Fila de revisão', valor: '37', detalhe: 'leituras duvidosas aguardando um humano', tom: 'warning' },
  { rotulo: 'Alertas abertos', valor: '14', detalhe: '9 matrícula não encontrada · 3 duplicados · 2 ilegíveis', tom: 'danger' },
  { rotulo: 'Banco de itens', valor: '1.284', detalhe: '37 pendentes de revisão · 58 rascunhos' },
];
