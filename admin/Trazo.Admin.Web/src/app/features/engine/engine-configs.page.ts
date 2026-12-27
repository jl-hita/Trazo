import { Component, ViewEncapsulation, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { UiBadgeComponent } from '../../shared/ui/ui-badge.component';
import { UiTableComponent } from '../../shared/ui/ui-table.component';
import { errorMessage } from '../../core/api-error';
import { formatUiDateTime } from '../../core/ui-format';
import { EngineApi } from './engine.api';
import type { ConfigSummary } from './engine.models';
import { CONFIG_STATE_LABEL, CONFIG_STATE_TONE, KIND_LABEL, label, shortHash } from './engine.logic';

/** Every sealed configuration, newest first, with the state the activation log gives it. */
@Component({
  selector: 'trazo-engine-configs',
  standalone: true,
  imports: [RouterLink, UiBadgeComponent, UiTableComponent],
  encapsulation: ViewEncapsulation.None,
  template: `
    @if (error()) { <p class="eng-error" role="alert">{{ error() }}</p> }
    <p class="eng-note">Una configuración sellada no se modifica nunca: una corrección es una versión nueva y volver atrás es una activación nueva. Los estados salen del registro de activaciones.</p>
    <trazo-table tableClass="eng-table">
      <thead><tr><th>Id</th><th>Tipo</th><th>Estado</th><th>Antecesora</th><th>Conjunto / modelo / regla</th><th>Creada</th><th>Hash</th><th></th></tr></thead>
      <tbody>
        @for (c of configs(); track c.configId) {
          <tr>
            <td><a [routerLink]="['/engine/configs', c.configId]">{{ c.configId }}</a></td>
            <td>{{ kind(c.changeKind) }}</td>
            <td><trazo-badge [tone]="tone[c.state]">{{ states[c.state] }}</trazo-badge></td>
            <td>{{ c.parentConfigId ?? '—' }}</td>
            <td>{{ c.contributionSet }} / {{ c.priorityModel }} / {{ c.selectionRule }}</td>
            <td>{{ when(c.createdAt) }}</td>
            <td class="eng-hash">{{ short(c.configHash) }}…</td>
            <td><a [routerLink]="['/engine/compare']" [queryParams]="{ from: c.parentConfigId ?? c.configId, to: c.configId }">Comparar con su antecesora</a></td>
          </tr>
        } @empty { <tr><td colspan="8" class="eng-muted">No hay configuraciones selladas.</td></tr> }
      </tbody>
    </trazo-table>
  `
})
export class EngineConfigsPage {
  private readonly api = inject(EngineApi);
  protected readonly configs = signal<ConfigSummary[]>([]);
  protected readonly error = signal('');
  protected readonly states = CONFIG_STATE_LABEL;
  protected readonly tone = CONFIG_STATE_TONE;
  protected readonly short = shortHash;

  constructor() { void this.load(); }

  protected kind(kind: string): string { return label(KIND_LABEL, kind); }
  protected when(iso: string): string { return formatUiDateTime(iso); }

  private async load(): Promise<void> {
    try { this.configs.set([...(await this.api.configs())].sort((a, b) => b.configId - a.configId)); } catch (e) { this.error.set(errorMessage(e)); }
  }
}
