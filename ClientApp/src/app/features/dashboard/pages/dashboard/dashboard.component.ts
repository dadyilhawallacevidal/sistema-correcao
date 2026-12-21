import { Component, computed, inject } from '@angular/core';
import { AuthService } from '@core/services/auth.service';
import { AvisoComponent } from '@shared/components/aviso';
import { PageHeaderComponent } from '@shared/components/page-header';
import { IndicadoresComponent } from '../../components/indicadores';
import { INDICADORES_PROVISORIOS } from '../../models/indicadores';

@Component({
  selector: 'app-dashboard-page',
  imports: [PageHeaderComponent, AvisoComponent, IndicadoresComponent],
  template: `
    <app-page-header [titulo]="saudacao()" [descricao]="descricao()" />
    @if (semClientes()) {
      <app-aviso tipo="danger">Você não tem clientes atribuídos. Peça acesso ao administrador.</app-aviso>
    }
    <app-aviso tipo="warning">
      <strong>Painel provisório.</strong> Os números abaixo são fictícios, apenas para mostrar o layout; os indicadores
      reais chegam com os módulos de avaliação e correção.
    </app-aviso>
    <app-indicadores [indicadores]="indicadores" />
  `,
})
export class DashboardComponent {
  private readonly auth = inject(AuthService);
  protected readonly indicadores = INDICADORES_PROVISORIOS;

  protected readonly semClientes = computed(() => this.auth.me()?.clientesDisponiveis.length === 0);

  protected readonly saudacao = computed(() => {
    const hora = new Date().getHours();
    const periodo = hora < 12 ? 'Bom dia' : hora < 18 ? 'Boa tarde' : 'Boa noite';
    const nome = this.auth.me()?.usuario.nome.split(' ')[0];
    return nome ? `${periodo}, ${nome}` : periodo;
  });

  protected readonly descricao = computed(() => {
    const data = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'full' }).format(new Date());
    const cliente = this.auth.me()?.clienteAtivo?.nome ?? 'sem cliente ativo';
    return `${data.charAt(0).toUpperCase()}${data.slice(1)} · ${cliente}`;
  });
}
