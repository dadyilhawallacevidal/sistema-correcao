import { Component, computed, inject, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, Coluna, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { classeEstado, opcoesEstado, rotuloEstado } from '@shared/utils/estados';
import { formatarData } from '@shared/utils/formatar';
import { Simulado } from '../../models/avaliacoes.model';
import { SimuladosService } from '../../services/simulados.service';

const anos = (): string[] => {
  const atual = new Date().getFullYear();
  return [atual + 1, atual, atual - 1, atual - 2].map(String);
};

@Component({
  selector: 'app-simulados-page',
  imports: [RouterLink, PageHeaderComponent, ConsultaComponent],
  templateUrl: './simulados.component.html',
})
export class SimuladosComponent {
  private readonly simulados = inject(SimuladosService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly consulta = viewChild<ConsultaComponent<Simulado>>(ConsultaComponent);

  protected readonly podeCriar = computed(
    () => temPerfilMinimo(this.auth.perfil(), 'AdminCliente') && !this.auth.restritoAUnidade(),
  );
  private readonly podeOperar = computed(() => temPerfilMinimo(this.auth.perfil(), 'Operador'));
  protected readonly buscar = (p: ParametrosListagem) => this.simulados.listar(p);

  protected readonly filtros: FiltroSelect[] = [
    { nome: 'situacao', rotulo: 'Situação', opcoes: opcoesEstado('simulado', 'Todas') },
    {
      nome: 'anoLetivo',
      rotulo: 'Ano letivo',
      opcoes: [{ valor: '', rotulo: 'Todos' }, ...anos().map((a) => ({ valor: a, rotulo: a }))],
    },
  ];

  protected readonly colunas: Coluna<Simulado>[] = [
    {
      titulo: 'Simulado',
      ordenar: 'nome',
      texto: (s) => s.nome,
      detalhe: (s) => `Código ${s.codigo} · ${s.anoLetivo}`,
    },
    {
      titulo: 'Período',
      ordenar: 'periodoInicio',
      texto: (s) => `${formatarData(s.periodoInicio)} a ${formatarData(s.periodoFim)}`,
    },
    { titulo: 'Turmas', num: true, texto: (s) => `${s.quantidadeTurmas}` },
    { titulo: 'Questões', num: true, texto: (s) => `${s.qtdQuestoes ?? '—'}` },
    {
      titulo: 'Situação',
      texto: (s) => rotuloEstado('simulado', s.situacao),
      pill: (s) => classeEstado('simulado', s.situacao),
    },
    {
      titulo: 'Cartões lidos',
      num: true,
      texto: (s) => (s.situacao === 'Rascunho' ? '—' : `${s.cartoesLidos} de ${s.participantes}`),
      detalhe: (s) =>
        s.situacao === 'Rascunho' || !s.participantes
          ? `${s.participantes} participante(s)`
          : `${Math.floor((100 * s.cartoesLidos) / s.participantes)}%`,
    },
  ];

  protected readonly acoes: AcaoLinha<Simulado>[] = [
    { rotulo: 'Abrir', executar: (s) => this.abrir(s, 'situacao') },
    {
      rotulo: 'Documentos',
      executar: (s) => this.abrir(s, 'documentos'),
      visivel: () => this.podeOperar(),
    },
    {
      rotulo: 'Resultados',
      executar: (s) =>
        void this.router.navigate(['/resultados'], { queryParams: { simuladoId: s.id } }),
      visivel: (s) => s.situacao !== 'Rascunho',
    },
  ];

  private abrir(simulado: Simulado, aba: string): void {
    void this.router.navigate(['/avaliacoes/simulados', simulado.id, aba]);
  }
}
