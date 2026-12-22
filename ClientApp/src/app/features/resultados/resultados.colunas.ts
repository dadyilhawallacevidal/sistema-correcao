import { Coluna } from '@shared/models/consulta.model';
import { classeEstado, rotuloEstado } from '@shared/utils/estados';
import { formatarNota, formatarNumero } from '@shared/utils/formatar';
import { ResultadoAluno, ResumoGrupo, ResumoTurma, ResumoUnidade } from './models/resultados.model';
import { notaDe, rotuloMotivo } from './resultados.rotulos';

const contagem = (valor: number | null) => formatarNumero(valor);

/** Uma coluna de média por disciplina do simulado. */
function mediasPorDisciplina<T extends ResumoGrupo>(disciplinas: string[]): Coluna<T>[] {
  return disciplinas.map((disciplina) => ({
    titulo: disciplina,
    num: true,
    texto: (g) => formatarNota(g.disciplinas.find((d) => d.disciplina === disciplina)?.media),
  }));
}

function colunasGrupo<T extends ResumoGrupo>(disciplinas: string[]): Coluna<T>[] {
  return [
    { titulo: 'Participantes', num: true, texto: (g) => contagem(g.participantes) },
    { titulo: 'Corrigidos', num: true, texto: (g) => contagem(g.corrigidos) },
    { titulo: 'Média', num: true, ordenar: 'media', texto: (g) => formatarNota(g.media) },
    ...mediasPorDisciplina<T>(disciplinas),
  ];
}

export function colunasTurmas(disciplinas: string[]): Coluna<ResumoTurma>[] {
  return [
    { titulo: 'Turma', ordenar: 'nome', texto: (t) => t.nome, detalhe: (t) => t.unidadeNome },
    ...colunasGrupo<ResumoTurma>(disciplinas),
  ];
}

export function colunasUnidades(disciplinas: string[]): Coluna<ResumoUnidade>[] {
  return [
    { titulo: 'Unidade', ordenar: 'nome', texto: (u) => u.nome },
    ...colunasGrupo<ResumoUnidade>(disciplinas),
  ];
}

export function colunasAlunos(disciplinas: string[]): Coluna<ResultadoAluno>[] {
  return [
    { titulo: 'Matrícula', ordenar: 'matricula', texto: (a) => a.matricula },
    { titulo: 'Aluno', ordenar: 'nome', texto: (a) => a.nome, detalhe: (a) => a.turmaNome },
    {
      titulo: 'Situação',
      texto: (a) =>
        a.motivo
          ? `${rotuloEstado('resultado', a.situacao)}: ${rotuloMotivo(a.motivo)}`
          : rotuloEstado('resultado', a.situacao),
      pill: (a) => classeEstado('resultado', a.situacao),
    },
    ...disciplinas.map((disciplina): Coluna<ResultadoAluno> => ({
      titulo: disciplina,
      num: true,
      texto: (a) => formatarNota(a.disciplinas.find((d) => d.disciplina === disciplina)?.nota),
    })),
    { titulo: 'Nota', num: true, ordenar: 'nota', texto: (a) => notaDe(a.nota, a.notaMaxima) },
    { titulo: 'Acertos', num: true, texto: (a) => contagem(a.acertos) },
    { titulo: 'Erros', num: true, texto: (a) => contagem(a.erros) },
    { titulo: 'Brancos', num: true, texto: (a) => contagem(a.brancos) },
    { titulo: 'Rasuras', num: true, texto: (a) => contagem(a.rasuras) },
    { titulo: 'Anuladas', num: true, texto: (a) => contagem(a.anuladas) },
  ];
}
