import { Component, computed, inject, input, output } from '@angular/core';
import { AvisoComponent } from '@shared/components/aviso';
import { LogosDisponiveis, ProblemaDesenho } from '../../../models/desenho.model';
import { EditorDesenho } from '../../estado/editor-desenho';
import { nomeDoElemento } from '../../utils/elementos';

/** Problemas do rascunho salvo (vêm do servidor) e o aviso de logo indisponível. */
@Component({
  selector: 'app-lista-problemas',
  imports: [AvisoComponent],
  templateUrl: './lista-problemas.component.html',
  styleUrl: './lista-problemas.component.scss',
})
export class ListaProblemasComponent {
  readonly problemas = input.required<ProblemaDesenho[]>();
  readonly logos = input<LogosDisponiveis>({ cliente: true, empresa: true });
  /** `false` enquanto o desenho nunca foi salvo. */
  readonly salvo = input(true);
  readonly selecionar = output<string>();

  protected readonly editor = inject(EditorDesenho);

  protected readonly itens = computed(() => {
    const elementos = this.editor.documento().elementos;
    return this.problemas().map((p) => {
      const alvo = elementos.find((e) => e.id === p.elementoId);
      return { ...p, alvo: alvo?.id ?? null, nome: alvo ? nomeDoElemento(alvo) : '' };
    });
  });

  /** Donos de logo usados no desenho e sem PNG ou JPEG no cadastro. */
  protected readonly logosEmFalta = computed(() => {
    const logos = this.logos();
    const donos = new Set(
      this.editor
        .documento()
        .elementos.flatMap((e) => (e.tipo === 'Logo' ? [e.dono] : [])),
    );
    return [...donos]
      .filter((dono) => !(dono === 'Cliente' ? logos.cliente : logos.empresa))
      .map((dono) => (dono === 'Cliente' ? 'do cliente' : 'da empresa'));
  });
}
