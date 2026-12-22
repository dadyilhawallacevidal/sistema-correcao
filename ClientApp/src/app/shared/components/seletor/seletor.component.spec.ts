import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { of } from 'rxjs';
import { FonteSeletor } from '@shared/services/fontes-seletor.service';
import { semAcento } from '@shared/utils/texto';
import { atualizar, elemento, textoDe } from '../../../../testing/apoio';
import { SeletorComponent } from './seletor.component';

interface Item {
  id: string;
  nome: string;
}

function fonte(itens: Item[]): FonteSeletor<Item> {
  return {
    buscar: (p) => {
      const achados = itens.filter((i) => semAcento(i.nome).includes(semAcento(p.busca ?? '')));
      const pagina = p.pagina ?? 1;
      const tamanho = p.tamanho ?? 20;
      return of({
        itens: achados.slice((pagina - 1) * tamanho, pagina * tamanho),
        total: achados.length,
        pagina,
        tamanho,
      });
    },
    obter: (id) => of(itens.find((i) => i.id === id)!),
    rotulo: (i) => i.nome,
  };
}

@Component({
  imports: [ReactiveFormsModule, SeletorComponent],
  template: `
    <app-seletor rotulo="Turma" [fonte]="turmas" [formControl]="turma" />
    <app-seletor rotulo="Unidades" [fonte]="unidades" [formControl]="varias" [multiplo]="true" />
  `,
})
class HospedeiroComponent {
  readonly turmas = fonte([
    { id: 'a', nome: '5º ano A' },
    { id: 'b', nome: '5º ano B' },
  ]);
  readonly unidades = fonte(
    Array.from({ length: 28 }, (_, i) => ({ id: `u${i}`, nome: `Escola ${i}` })),
  );
  readonly turma = new FormControl<string | null>('a');
  readonly varias = new FormControl<string[]>([], { nonNullable: true });
}

describe('SeletorComponent', () => {
  beforeEach(() => TestBed.configureTestingModule({}));

  const criar = async () => {
    const fixture = TestBed.createComponent(HospedeiroComponent);
    await atualizar(fixture);
    await atualizar(fixture);
    const [turma, unidades] = fixture.nativeElement.querySelectorAll(
      'input',
    ) as NodeListOf<HTMLInputElement>;
    return { fixture, host: fixture.componentInstance, turma, unidades };
  };
  const opcoes = (fixture: Awaited<ReturnType<typeof criar>>['fixture']) =>
    [...fixture.nativeElement.querySelectorAll('[role=option]')] as HTMLElement[];
  const tecla = (campo: HTMLInputElement, key: string) =>
    campo.dispatchEvent(new KeyboardEvent('keydown', { key }));

  it('shows the label of the initial value and writes the chosen id', async () => {
    const { fixture, host, turma } = await criar();
    expect(turma.value).toBe('5º ano A');

    turma.dispatchEvent(new Event('focus'));
    await atualizar(fixture);
    expect(opcoes(fixture)).toHaveLength(2);
    tecla(turma, 'ArrowDown');
    tecla(turma, 'ArrowDown');
    tecla(turma, 'Enter');
    await atualizar(fixture);

    expect(host.turma.value).toBe('b');
    expect(turma.value).toBe('5º ano B');
    expect(opcoes(fixture)).toHaveLength(0);
    elemento<HTMLButtonElement>(fixture, '[aria-label="Limpar Turma"]').click();
    expect(host.turma.value).toBeNull();
  });

  it('searches after a pause, pages, and keeps several choices', async () => {
    const { fixture, host, unidades } = await criar();
    unidades.dispatchEvent(new Event('focus'));
    await atualizar(fixture);
    expect(opcoes(fixture)).toHaveLength(10);
    elemento<HTMLButtonElement>(fixture, '.lista button').click();
    await atualizar(fixture);
    expect(opcoes(fixture)).toHaveLength(20);

    opcoes(fixture)[0].click();
    opcoes(fixture)[1].click();
    await atualizar(fixture);
    expect(host.varias.value).toHaveLength(2);
    expect(fixture.nativeElement.querySelectorAll('.fichas li')).toHaveLength(2);

    vi.useFakeTimers();
    unidades.value = 'ver-o-peso';
    unidades.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(300);
    vi.useRealTimers();
    await atualizar(fixture);
    expect(textoDe(fixture)).toContain('Nada encontrado.');
  });

  it('follows the control being disabled', async () => {
    const { fixture, host, turma } = await criar();
    host.turma.disable();
    await atualizar(fixture);
    expect(turma.disabled).toBe(true);
    expect(fixture.nativeElement.querySelector('[aria-label="Limpar Turma"]')).toBeNull();
  });
});
