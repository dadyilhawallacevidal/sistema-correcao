import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { DialogoComponent } from '@shared/components/dialogo';
import { ToastsComponent } from '@shared/components/toasts';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, ToastsComponent, DialogoComponent],
  template: `
    <router-outlet />
    <app-toasts />
    <app-dialogo />
  `,
})
export class App {}
