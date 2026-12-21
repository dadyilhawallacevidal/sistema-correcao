import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
  provideZoneChangeDetection,
} from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { authInterceptor } from '@core/interceptors/auth.interceptor';
import { erroInterceptor } from '@core/interceptors/erro.interceptor';
import { AuthService } from '@core/services/auth.service';
import { environment } from '@env/environment';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes, withComponentInputBinding()),
    // Ordem importa: o de erro vê o resultado após o refresh; o do ambiente (mock) fica por último.
    provideHttpClient(withInterceptors([erroInterceptor, authInterceptor, ...environment.interceptores])),
    // Recupera a sessão antes da primeira navegação, para os guards decidirem certo.
    provideAppInitializer(() => inject(AuthService).restaurar()),
  ],
};
