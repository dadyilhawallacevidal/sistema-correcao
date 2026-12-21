import { HttpContextToken } from '@angular/common/http';

/** Quem chama trata o erro na própria tela: sem toast global. */
export const SEM_TOAST = new HttpContextToken(() => false);
