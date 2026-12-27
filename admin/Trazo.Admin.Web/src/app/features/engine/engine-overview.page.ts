import { Component, ViewEncapsulation, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { UiBadgeComponent } from '../../shared/ui/ui-badge.component';
import { UiTableComponent } from '../../shared/ui/ui-table.component';
import { errorMessage } from '../../core/api-error';
import { formatUiDateTime } from '../../core/ui-format';
import { EngineApi } from './engine.api';
import type { ConfigSummary, EngineOverview } from './engine.models';
import { CONFIG_STATE_LABEL, CONFIG_STATE_TONE, KIND_LABEL, label, shortHash } from './engine.logic';

/** What is in force, who put it there, the three versioned components and whether the active catalog is covered. */
@Component({
  selector: 'trazo-engine-overview',
  standalone: true,
  imports: [RouterLink, UiBadgeComponent, UiTableComponent],
  encapsulation: ViewEncapsulation.None,
  template: `
    @if (error()) { <p class="eng-error" role="alert">{{ error() }}</p> }
    @if (overview(); as o) {
      <section class="eng-card" aria-label="Configuración en vigor">
        <h2>Configuración en vigor</h2>
        @if (active(); as a) {
          <p class="eng-big"><a [routerLink]="['/engine/configs', a.configId]">Configuración {{ a.configId }}</a>
            <trazo-badge tone="success">Activa</trazo-badge> <span class="eng-muted">{{ kind(a.changeKind) }}</span></p>
          <dl class="eng-facts">
            <dt>Hash del manifiesto</dt><dd class="eng-hash">{{ a.configHash }}</dd>
            <dt>En vigor desde</dt><dd>{{ o.activatedAt ? when(o.activatedAt) : 'desde el arranque (configuración original)' }}</dd>
            <dt>Activada por</dt><dd>{{ o.activatedByEmail ?? o.activatedByRole ?? 'no consta en la auditoría propia (anterior a ella)' }}</dd>
            <dt>Motivo</dt><dd>{{ o.activationReason ?? '—' }}</dd>
          </dl>
        } @else { <p class="eng-muted">No hay configuración en vigor.</p> }
      </section>

      <section class="eng-card" aria-label="Componentes">
        <h2>Componentes versionados</h2>
        <p class="eng-note">Cada componente tiene su propia numeración. Una configuración elige una versión de cada uno; no se publican necesariamente juntos.</p>
        <trazo-table tableClass="eng-table">
          <thead><tr><th>Componente</th><th class="num">En vigor</th><th class="num">Última publicada</th><th class="num">Versiones</th></tr></thead>
          <tbody>
            @for (c of o.components; track c.component) {
              <tr><td>{{ c.component }}</td><td class="num">{{ c.activeVersion ?? '—' }}</td><td class="num">{{ c.latestVersion }}</td><td class="num">{{ c.versions }}</td></tr>
            }
            <tr><td>Catálogo de ejercicios</td><td class="num">{{ o.catalogActive }} activos</td><td class="num">{{ o.catalogItems }} en total</td><td class="num">tabla viva, no versionada</td></tr>
          </tbody>
        </trazo-table>
        <p class="eng-note">{{ o.components[0]?.lifecycle }}</p>
      </section>

      <section class="eng-card" aria-label="Cobertura del catálogo">
        <h2>Cobertura del catálogo activo</h2>
        <p class="eng-big">{{ o.activeCovered }} de {{ o.catalogActive }} ejercicios activos los conoce la configuración en vigor</p>
        @if (o.activeNotCovered.length) {
          <p class="eng-warn" role="status">La configuración en vigor no conoce {{ o.activeNotCovered.length }} ejercicio(s) activo(s): {{ o.activeNotCovered.join(', ') }}. La comprobación funcional del despliegue lo rechaza. Una ampliación de catálogo lo resuelve sin tocar lo existente (<a routerLink="/engine/proposals">Propuestas</a>).</p>
        }
      </section>

      <section class="eng-card" aria-label="Estado de las operaciones">
        <h2>Operaciones desde el panel</h2>
        <p>{{ o.configCount }} configuraciones selladas · {{ o.sealedNotActivated }} publicada(s) sin activar</p>
        @if (o.capabilities.blockers.length) {
          <div class="eng-blocked"><b>No disponibles ahora</b><ul>@for (b of o.capabilities.blockers; track b) { <li>{{ b }}</li> }</ul></div>
        } @else { <p class="eng-ok">Puedes publicar y activar desde este panel (cada operación pide su propia prueba).</p> }
        @for (f of o.findings; track f) { <p class="eng-error">{{ f }}</p> }
      </section>
    } @else if (!error()) { <p class="eng-muted" role="status">Cargando…</p> }
  `
})
export class EngineOverviewPage {
  private readonly api = inject(EngineApi);
  protected readonly overview = signal<EngineOverview | null>(null);
  protected readonly active = signal<ConfigSummary | null>(null);
  protected readonly error = signal('');
  protected readonly stateLabel = CONFIG_STATE_LABEL;
  protected readonly stateTone = CONFIG_STATE_TONE;
  protected readonly short = shortHash;

  constructor() { void this.load(); }

  protected kind(kind: string): string { return label(KIND_LABEL, kind); }
  protected when(iso: string): string { return formatUiDateTime(iso); }

  private async load(): Promise<void> {
    try {
      const [overview, configs] = await Promise.all([this.api.overview(), this.api.configs()]);
      this.overview.set(overview);
      this.active.set(configs.find(c => c.configId === overview.activeConfigId) ?? null);
    } catch (e) { this.error.set(errorMessage(e)); }
  }
}
