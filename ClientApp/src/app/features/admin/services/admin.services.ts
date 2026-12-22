import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  Cliente,
  ClientePayload,
  Empresa,
  EmpresaCriada,
  EmpresaPayload,
  PerfilCatalogo,
  Unidade,
  UnidadePayload,
  Usuario,
  UsuarioCriado,
  UsuarioPayload,
  Vinculo,
} from '../models/admin.model';
import { RecursoComLogoService, RecursoService } from '@shared/services/recurso.service';

@Injectable({ providedIn: 'root' })
export class EmpresasService extends RecursoComLogoService<Empresa, EmpresaPayload, EmpresaCriada> {
  constructor() {
    super('empresas');
  }
}

@Injectable({ providedIn: 'root' })
export class ClientesService extends RecursoComLogoService<Cliente, ClientePayload> {
  constructor() {
    super('clientes');
  }
}

@Injectable({ providedIn: 'root' })
export class UnidadesService extends RecursoService<Unidade, UnidadePayload> {
  constructor() {
    super('unidades');
  }

  distritos(): Observable<string[]> {
    return this.http.get<string[]>(`${this.url}/distritos`);
  }
}

@Injectable({ providedIn: 'root' })
export class UsuariosService extends RecursoService<Usuario, UsuarioPayload, UsuarioCriado> {
  constructor() {
    super('usuarios');
  }

  redefinirSenha(id: string): Observable<{ usuarioId: string; senhaTemporaria: string }> {
    return this.http.post<{ usuarioId: string; senhaTemporaria: string }>(
      `${this.url}/${id}/redefinir-senha`,
      null,
    );
  }

  vinculos(id: string): Observable<Vinculo[]> {
    return this.http.get<Vinculo[]>(`${this.url}/${id}/vinculos`);
  }

  vincular(id: string, clienteId: string, unidadeId: string | null): Observable<Vinculo> {
    return this.http.put<Vinculo>(`${this.url}/${id}/vinculos/${clienteId}`, { unidadeId });
  }

  desvincular(id: string, clienteId: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}/vinculos/${clienteId}`);
  }

  perfis(): Observable<PerfilCatalogo[]> {
    return this.http.get<PerfilCatalogo[]>(this.url.replace(/usuarios$/, 'perfis'));
  }
}
