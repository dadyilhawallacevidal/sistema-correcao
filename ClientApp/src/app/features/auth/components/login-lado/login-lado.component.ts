import { Component, input } from '@angular/core';
import { Identidade } from '@core/models/auth.model';
import { MarcaComponent } from '@shared/components/marca';

@Component({
  selector: 'app-login-lado',
  imports: [MarcaComponent],
  template: `
    <div>
      <div class="marca">
        <app-marca [nome]="identidade()?.empresa?.nome ?? 'Plataforma'" [logoUrl]="identidade()?.empresa?.logoUrl" />
        <div>
          <strong data-teste="empresa">{{ identidade()?.empresa?.nome ?? 'Plataforma de correção' }}</strong>
          <small>Plataforma de correção de avaliações</small>
        </div>
      </div>
      <h1>Da aplicação ao resultado, em uma única plataforma.</h1>
      <p>Geração de cartões, leitura óptica própria, correção, alertas, relatórios e TRI para redes de ensino.</p>
    </div>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      justify-content: center;
      padding: 3rem;
      color: var(--on-brand);
      position: relative;
      overflow: hidden;
      background:
        radial-gradient(1200px 600px at -10% -10%, var(--brand-dark-soft), transparent 60%),
        linear-gradient(160deg, var(--brand-primary) 0%, var(--brand-dark) 100%);
    }
    :host::after {
      content: '';
      position: absolute;
      right: -120px;
      bottom: -120px;
      width: 420px;
      height: 420px;
      border-radius: 50%;
      border: 60px solid rgba(255, 255, 255, 0.06);
    }
    .marca {
      display: flex;
      align-items: center;
      gap: 0.875rem;
    }
    app-marca {
      --marca-tamanho: 48px;
      --marca-raio: var(--radius-md);
      --marca-fundo: #fff;
    }
    strong {
      display: block;
      font-family: var(--font-ui);
    }
    small,
    p {
      color: var(--on-brand-muted);
    }
    h1 {
      font-size: 2.25rem;
      max-width: 520px;
      margin: 1.5rem 0 0.75rem;
    }
    p {
      max-width: 480px;
      font-size: var(--fs-md);
    }
    @media (max-width: 820px) {
      :host {
        padding: 1.5rem;
      }
      h1 {
        font-size: 1.5rem;
      }
    }
  `,
})
export class LoginLadoComponent {
  readonly identidade = input<Identidade | null>(null);
}
