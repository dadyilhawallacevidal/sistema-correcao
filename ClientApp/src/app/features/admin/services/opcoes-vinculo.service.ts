import { Injectable, inject } from '@angular/core';
import { Observable, map, of } from 'rxjs';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { Opcao } from '@shared/models/campo.model';
import { ClientesService, UnidadesService } from './admin.services';

/** Clientes e unidades que o usuário logado pode usar num vínculo. */
@Injectable({ providedIn: 'root' })
export class OpcoesVinculoService {
  private readonly auth = inject(AuthService);
  private readonly clientes = inject(ClientesService);
  private readonly unidades = inject(UnidadesService);

  clientesDa(empresaId: string | null): Observable<Opcao<string>[]> {
    // AdminCliente só vincula ao cliente ativo e não lista `/clientes`.
    if (!temPerfilMinimo(this.auth.perfil(), 'AdminEmpresa')) {
      const ativo = this.auth.me()?.clienteAtivo;
      return of(ativo ? [{ valor: ativo.id, rotulo: ativo.nome }] : []);
    }
    if (!empresaId) return of([]);
    return this.clientes
      .listarTodos({ empresaId, ativo: true })
      .pipe(map((lista) => lista.filter((c) => c.empresaId === empresaId).map((c) => ({ valor: c.id, rotulo: c.nome }))));
  }

  /** `GET /unidades` só enxerga o cliente ativo; para os demais, rede toda. */
  unidadesDo(clienteId: string): Observable<Opcao<string>[]> {
    if (!clienteId || clienteId !== this.auth.me()?.clienteAtivo?.id) return of([]);
    return this.unidades
      .listarTodos({ ativo: true })
      .pipe(map((lista) => lista.map((u) => ({ valor: u.id, rotulo: u.nome }))));
  }
}
