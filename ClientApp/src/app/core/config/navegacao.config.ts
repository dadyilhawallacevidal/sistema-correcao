import { Perfil } from '../models/perfil.model';

export interface ItemMenu {
  rotulo: string;
  /** Sem rota = módulo de fase futura ("em breve"). */
  rota?: string;
  /** Outras rotas que mantêm o item marcado. */
  tambem?: string[];
  perfilMinimo?: Perfil;
  /** `d` de um SVG 24×24 em traço. */
  icone: string;
}

export interface GrupoMenu {
  titulo: string;
  itens: ItemMenu[];
}

const ICONE = {
  painel: 'M3 3h8v8H3zM13 3h8v5h-8zM13 10h8v11h-8zM3 13h8v8H3z',
  pessoas: 'M9 11.5a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7M2.5 20a6.5 6.5 0 0 1 13 0M16 4a3.5 3.5 0 0 1 0 7M18 13.5a6 6 0 0 1 3.5 6.5',
  escola: 'M3 21V9l9-5 9 5v12M9 21v-6h6v6',
  lista: 'M5 3h14v18H5zM9 8h6M9 12h6M9 16h3',
  documento: 'M14 3H5v18h14V8zM14 3v5h5',
  leitura: 'M7 9.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5M17 9.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5M7 19.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5M17 19.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5',
  alerta: 'M12 3 2.5 20h19zM12 10v5M12 17.5v.5',
  barras: 'M4 20V10M10 20V4M16 20v-7M22 20H2',
  linha: 'M3 3v18h18M7 15l4-5 4 3 5-7',
  curva: 'M3 18c4 0 5-12 9-12s5 12 9 12',
  empresa: 'M3 7h18v14H3zM8 7V3h8v4M3 13h18',
  usuario: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8M4 21a8 8 0 0 1 16 0',
  template: 'M3 3h18v18H3zM3 9h18M9 21V9',
  importar: 'M12 3v12M7 10l5 5 5-5M4 21h16',
  revisao: 'M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7-10-7-10-7M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6',
};

export const MENU: GrupoMenu[] = [
  { titulo: 'Visão geral', itens: [{ rotulo: 'Dashboard', rota: '/dashboard', icone: ICONE.painel }] },
  {
    titulo: 'Cadastros',
    itens: [
      { rotulo: 'Alunos', rota: '/cadastros/alunos', perfilMinimo: 'Leitor', icone: ICONE.pessoas },
      { rotulo: 'Turmas', rota: '/cadastros/turmas', perfilMinimo: 'Leitor', icone: ICONE.escola },
      { rotulo: 'Importar alunos', rota: '/cadastros/importacao', perfilMinimo: 'Operador', icone: ICONE.importar },
    ],
  },
  {
    titulo: 'Avaliação',
    itens: [
      { rotulo: 'Templates de cartão', rota: '/templates', perfilMinimo: 'Operador', icone: ICONE.template },
      { rotulo: 'Banco de itens', icone: ICONE.lista },
      { rotulo: 'Simulados', rota: '/avaliacoes/simulados', perfilMinimo: 'Leitor', icone: ICONE.documento },
      { rotulo: 'QSE', icone: ICONE.lista },
      { rotulo: 'Discursivo', icone: ICONE.documento },
    ],
  },
  {
    titulo: 'Correção',
    itens: [
      { rotulo: 'Lotes e fila OMR', rota: '/leitura/lotes', perfilMinimo: 'Operador', icone: ICONE.leitura },
      { rotulo: 'Revisão', rota: '/leitura/revisao', perfilMinimo: 'Operador', icone: ICONE.revisao },
      { rotulo: 'Alertas', rota: '/leitura/alertas', perfilMinimo: 'Operador', icone: ICONE.alerta },
    ],
  },
  {
    titulo: 'Análise',
    itens: [
      { rotulo: 'Resultados', rota: '/resultados', perfilMinimo: 'Leitor', icone: ICONE.barras },
      { rotulo: 'Relatórios e BI', icone: ICONE.linha },
      { rotulo: 'TRI / Proficiência', icone: ICONE.curva },
    ],
  },
  {
    titulo: 'Administração',
    itens: [
      {
        rotulo: 'Empresas e clientes',
        rota: '/admin/empresas',
        tambem: ['/admin/clientes'],
        perfilMinimo: 'AdminEmpresa',
        icone: ICONE.empresa,
      },
      { rotulo: 'Unidades', rota: '/admin/unidades', perfilMinimo: 'Leitor', icone: ICONE.escola },
      { rotulo: 'Usuários e perfis', rota: '/admin/usuarios', perfilMinimo: 'AdminCliente', icone: ICONE.usuario },
    ],
  },
];
