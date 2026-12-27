import { Component, ViewEncapsulation } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

/** Frame of the engine administration: the sections, one route each so a link can point at an exact view. */
@Component({
  selector: 'trazo-engine-shell',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  encapsulation: ViewEncapsulation.None,
  styleUrl: './engine.scss',
  template: `
    <div class="page-heading">
      <div>
        <p class="eyebrow">Gobierno del motor</p>
        <h1>Configuraciones del motor</h1>
        <p class="subtitle">Qué configuración está en vigor, cómo se llegó a ella y qué operaciones están permitidas. Publicar y activar son operaciones distintas.</p>
      </div>
    </div>
    <nav class="eng-tabs" aria-label="Secciones del motor">
      <a routerLink="/engine" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Resumen</a>
      <a routerLink="/engine/configs" routerLinkActive="active">Configuraciones</a>
      <a routerLink="/engine/proposals" routerLinkActive="active">Propuestas</a>
      <a routerLink="/engine/compare" routerLinkActive="active">Comparar</a>
      <a routerLink="/engine/audit" routerLinkActive="active">Auditoría</a>
    </nav>
    <router-outlet />
  `
})
export class EngineShellComponent {}
