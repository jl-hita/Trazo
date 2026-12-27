import { Component, ViewEncapsulation, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { UiBadgeComponent } from '../../shared/ui/ui-badge.component';
import { UiButtonComponent } from '../../shared/ui/ui-button.component';
import { UiTableComponent } from '../../shared/ui/ui-table.component';
import { errorMessage } from '../../core/api-error';
import { EngineApi } from './engine.api';
import type { ComponentComparison, ConfigComparison, ConfigSummary } from './engine.models';
import { CONFIG_STATE_LABEL, KIND_LABEL, label, shortHash } from './engine.logic';

/** What exactly changed between two sealed configurations, component by component, and what stayed identical. Everything shown is computed by the server from the sealed content. */
@Component({
  selector: 'trazo-engine-compare',
  standalone: true,
  imports: [FormsModule, UiBadgeComponent, UiButtonComponent, UiTableComponent],
  encapsulation: ViewEncapsulation.None,
  template: `
    <form class="eng-filters" (ngSubmit)="compare()">
      <label>Desde (base)<select name="from" [ngModel]="from()" (ngModelChange)="from.set($event)">
        @for (c of configs(); track c.configId) { <option [ngValue]="c.configId">{{ c.configId }} · {{ kind(c.changeKind) }} · {{ states[c.state] }}</option> }</select></label>
      <label>Hasta (comparada)<select name="to" [ngModel]="to()" (ngModelChange)="to.set($event)">
        @for (c of configs(); track c.configId) { <option [ngValue]="c.configId">{{ c.configId }} · {{ kind(c.changeKind) }} · {{ states[c.state] }}</option> }</select></label>
      <trazo-button variant="primary" type="submit" [loading]="loading()" [disabled]="from() === null || to() === null">Comparar</trazo-button>
    </form>
    @if (error()) { <p class="eng-error" role="alert">{{ error() }}</p> }
    @if (result(); as r) {
      <section class="eng-card">
        <h2>Configuración {{ r.from.configId }} → {{ r.to.configId }}</h2>
        <dl class="eng-facts">
          <dt>Base</dt><dd>{{ kind(r.from.changeKind) }} · {{ states[r.from.state] }} · <span class="eng-hash">{{ r.from.configHash }}</span></dd>
          <dt>Comparada</dt><dd>{{ kind(r.to.changeKind) }} · {{ states[r.to.state] }} · <span class="eng-hash">{{ r.to.configHash }}</span></dd>
        </dl>
        <h3>Invariantes que se conservan</h3>
        @if (r.invariants.length) { <ul class="eng-checks">@for (i of r.invariants; track i) { <li><trazo-badge tone="success">Se conserva</trazo-badge> {{ i }}</li> }</ul> }
        @else { <p class="eng-muted">Ningún invariante de conservación se cumple por completo entre estas dos versiones.</p> }
        <ul class="eng-checks">
          <li><trazo-badge [tone]="r.objectiveSectionChanged ? 'warning' : 'neutral'">{{ r.objectiveSectionChanged ? 'Cambia' : 'Sin cambios' }}</trazo-badge> sección de prioridades por objetivo</li>
          <li><trazo-badge [tone]="r.selectionRuleChanged ? 'warning' : 'neutral'">{{ r.selectionRuleChanged ? 'Cambia' : 'Sin cambios' }}</trazo-badge> regla de selección</li>
        </ul>
        @for (d of r.ruleParameterChanges; track d.id) { <p class="eng-note">Regla: {{ d.id }}: {{ d.from }} → {{ d.to }}</p> }
      </section>
      @for (c of components(r); track c.component) {
        <section class="eng-card">
          <h2>{{ c.component }} <trazo-badge [tone]="c.identical ? 'neutral' : 'info'">{{ c.identical ? 'Idéntico' : 'Con diferencias' }}</trazo-badge></h2>
          <dl class="eng-facts">
            <dt>Versiones</dt><dd>{{ c.fromVersion }} → {{ c.toVersion }}</dd>
            <dt>Hashes</dt><dd class="eng-hash">{{ short(c.fromHash) }}… → {{ short(c.toHash) }}…</dd>
            <dt>Añadidos / eliminados / modificados / sin cambios</dt><dd>{{ c.added.length }} / {{ c.removed.length }} / {{ c.changed.length }} / {{ c.unchangedCount }}</dd>
          </dl>
          @if (c.added.length) { <p><b>Añadidos:</b> {{ c.added.join(', ') }}</p> }
          @if (c.removed.length) { <p class="eng-warn"><b>Eliminados:</b> {{ c.removed.join(', ') }}</p> }
          @if (c.changed.length) {
            <trazo-table tableClass="eng-table"><thead><tr><th>Ejercicio</th><th>Antes</th><th>Después</th></tr></thead>
              <tbody>@for (d of c.changed; track d.id) { <tr><td>{{ d.id }}</td><td>{{ d.from }}</td><td>{{ d.to }}</td></tr> }</tbody></trazo-table>
          }
          @if (c.truncated) { <p class="eng-note">La lista está recortada a las primeras entradas.</p> }
        </section>
      }
      <section class="eng-card">
        <h2>Límites de lo que se muestra</h2>
        @for (l of r.limitations; track l) { <p class="eng-note">{{ l }}</p> }
        <p class="eng-note">Esta pantalla no incluye el impacto sobre planes: ese dato lo produce la comparación en sombra sin conexión (ver la documentación) y solo se publica con sus límites.</p>
      </section>
    }
  `
})
export class EngineComparePage {
  private readonly api = inject(EngineApi);
  private readonly route = inject(ActivatedRoute);
  protected readonly configs = signal<ConfigSummary[]>([]);
  protected readonly from = signal<number | null>(null);
  protected readonly to = signal<number | null>(null);
  protected readonly result = signal<ConfigComparison | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly states = CONFIG_STATE_LABEL;
  protected readonly short = shortHash;

  constructor() { void this.init(); }

  protected kind(kind: string): string { return label(KIND_LABEL, kind); }
  protected components(r: ConfigComparison): ComponentComparison[] { return [r.contributionSet, r.priorityModel, r.liftSpecificity]; }

  private async init(): Promise<void> {
    try {
      const configs = [...(await this.api.configs())].sort((a, b) => a.configId - b.configId);
      this.configs.set(configs);
      const q = this.route.snapshot.queryParamMap;
      const from = Number(q.get('from'));
      const to = Number(q.get('to'));
      this.from.set(from > 0 ? from : configs[0]?.configId ?? null);
      this.to.set(to > 0 ? to : configs[configs.length - 1]?.configId ?? null);
      if (from > 0 && to > 0) await this.compare();
    } catch (e) { this.error.set(errorMessage(e)); }
  }

  protected async compare(): Promise<void> {
    const from = this.from();
    const to = this.to();
    if (from === null || to === null) return;
    this.loading.set(true);
    this.error.set('');
    try { this.result.set(await this.api.compare(from, to)); } catch (e) { this.result.set(null); this.error.set(errorMessage(e)); } finally { this.loading.set(false); }
  }
}
