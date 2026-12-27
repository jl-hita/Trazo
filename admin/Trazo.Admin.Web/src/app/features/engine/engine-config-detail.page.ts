import { Component, ViewChild, ViewEncapsulation, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { UiBadgeComponent } from '../../shared/ui/ui-badge.component';
import { UiTableComponent } from '../../shared/ui/ui-table.component';
import { errorMessage } from '../../core/api-error';
import { formatUiDateTime } from '../../core/ui-format';
import { EngineApi } from './engine.api';
import type { ConfigDetail, EngineOperationReport, EngineOverview } from './engine.models';
import { CONFIG_STATE_LABEL, CONFIG_STATE_TONE, KIND_LABEL, OPERATION_LABEL, OUTCOME_LABEL, OUTCOME_TONE, activationBlockers, label, operationFor } from './engine.logic';
import { EngineOperationPanelComponent, type OperationSubmit } from './engine-operation-panel.component';

/** One configuration: identity, parts, integrity recomputed by the server, activations, audit and, when allowed, the activation (or the return to it). */
@Component({
  selector: 'trazo-engine-config-detail',
  standalone: true,
  imports: [RouterLink, UiBadgeComponent, UiTableComponent, EngineOperationPanelComponent],
  encapsulation: ViewEncapsulation.None,
  template: `
    @if (error()) { <p class="eng-error" role="alert">{{ error() }}</p> }
    @if (detail(); as d) {
      <section class="eng-card">
        <h2>Configuración {{ d.summary.configId }}
          <trazo-badge [tone]="tone[d.summary.state]">{{ states[d.summary.state] }}</trazo-badge></h2>
        <dl class="eng-facts">
          <dt>Tipo</dt><dd>{{ kind(d.summary.changeKind) }}</dd>
          <dt>Antecesora</dt><dd>@if (d.summary.parentConfigId) { <a [routerLink]="['/engine/configs', d.summary.parentConfigId]">{{ d.summary.parentConfigId }}</a> } @else { ninguna }</dd>
          <dt>Relación con la activa</dt><dd>{{ d.relationToActive }}</dd>
          <dt>Creada</dt><dd>{{ when(d.summary.createdAt) }} · rol {{ d.summary.authorRole }}</dd>
          <dt>Nota de autoría</dt><dd>{{ d.summary.note }}</dd>
          <dt>Hash del manifiesto</dt><dd class="eng-hash">{{ d.summary.configHash }}</dd>
          <dt>Activaciones</dt><dd>{{ d.summary.activationCount }}@if (d.summary.lastActivatedAt) { · última {{ when(d.summary.lastActivatedAt) }} }</dd>
        </dl>
        <p><a [routerLink]="['/engine/compare']" [queryParams]="{ from: d.summary.parentConfigId ?? d.summary.configId, to: d.summary.configId }">Comparar con su antecesora</a>
          @if (overview()?.activeConfigId; as activeId) { · <a [routerLink]="['/engine/compare']" [queryParams]="{ from: activeId, to: d.summary.configId }">Comparar con la activa</a> }</p>
      </section>

      <section class="eng-card">
        <h2>Componentes que elige</h2>
        <trazo-table tableClass="eng-table">
          <thead><tr><th>Componente</th><th class="num">Versión</th><th>Hash del contenido</th><th>Origen</th><th>Publicada</th></tr></thead>
          <tbody>
            @for (part of parts(); track part.name) {
              <tr><td>{{ part.name }}</td><td class="num">{{ part.v.version }}</td><td class="eng-hash">{{ part.v.contentHash }}</td><td>{{ part.v.basis }}</td><td>{{ when(part.v.publishedAt) }}</td></tr>
            }
          </tbody>
        </trazo-table>
      </section>

      <section class="eng-card">
        <h2>Comprobaciones que el servidor recalcula ahora</h2>
        <ul class="eng-checks">
          @for (c of d.integrity; track c.name) {
            <li [class.bad]="!c.ok"><trazo-badge [tone]="c.ok ? 'success' : 'danger'">{{ c.ok ? 'Coincide' : 'No coincide' }}</trazo-badge> hash de {{ c.name }}</li>
          }
          <li [class.bad]="!d.resolvesInEngine"><trazo-badge [tone]="d.resolvesInEngine ? 'success' : 'danger'">{{ d.resolvesInEngine ? 'Resuelve' : 'No resuelve' }}</trazo-badge> el motor puede cargarla{{ d.resolutionFailure ? ': ' + d.resolutionFailure : '' }}</li>
        </ul>
        @for (l of d.limitations; track l) { <p class="eng-note">{{ l }}</p> }
      </section>

      <section class="eng-card">
        <h2>Activaciones y auditoría</h2>
        @if (d.activations.length) {
          <trazo-table tableClass="eng-table">
            <thead><tr><th>Id de activación</th><th>Cuándo</th><th>Rol</th><th>Motivo registrado</th></tr></thead>
            <tbody>@for (a of d.activations; track a.activationId) { <tr><td class="eng-hash">{{ a.activationId }}</td><td>{{ when(a.activatedAt) }}</td><td>{{ a.actorRole }}</td><td>{{ a.reason }}</td></tr> }</tbody>
          </trazo-table>
        } @else { <p class="eng-muted">Nunca se ha activado.</p> }
        @if (d.audit.length) {
          <h3>Últimos eventos de auditoría</h3>
          <ul class="eng-checks">@for (e of d.audit; track e.eventId) {
            <li><trazo-badge [tone]="outcomeTone[e.outcome]">{{ outcomeLabel[e.outcome] }}</trazo-badge> {{ op(e.operation) }} · {{ when(e.occurredAt) }} · {{ e.actorEmail ?? e.actorRole }}</li>
          }</ul>
          <p><a [routerLink]="['/engine/audit']" [queryParams]="{ configId: d.summary.configId }">Ver toda la auditoría de esta configuración</a></p>
        }
      </section>

      @if (operation(); as op) {
        <trazo-engine-operation-panel #panel
          [kind]="op" [title]="op === 'activate' ? 'Activar esta configuración' : 'Volver a esta configuración'"
          [consequence]="op === 'activate'
            ? 'El motor empezará a usar esta configuración para los planes que se generen desde ahora. Los planes ya creados conservan la que usaron. Se puede deshacer volviendo a la anterior, que es una activación nueva.'
            : 'Es una activación nueva que apunta a una configuración sellada anterior. No se borra ni se edita nada del registro.'"
          [actionLabel]="op === 'activate' ? 'Activar' : 'Volver a esta configuración'" [word]="op === 'activate' ? 'ACTIVAR' : 'VOLVER'" [needsReason]="true"
          [reference]="reference()" [blockers]="blockers()" [busy]="busy()" [result]="result()" [error]="opError()" (submitted)="run($event)" />
      } @else if (blockers().length) {
        <p class="eng-note">{{ blockers()[0] }}</p>
      }
    } @else if (!error()) { <p class="eng-muted" role="status">Cargando…</p> }
  `
})
export class EngineConfigDetailPage {
  private readonly api = inject(EngineApi);
  private readonly route = inject(ActivatedRoute);
  @ViewChild('panel') private panel?: EngineOperationPanelComponent;

  protected readonly detail = signal<ConfigDetail | null>(null);
  protected readonly overview = signal<EngineOverview | null>(null);
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly result = signal<EngineOperationReport | null>(null);
  protected readonly opError = signal('');
  protected readonly states = CONFIG_STATE_LABEL;
  protected readonly tone = CONFIG_STATE_TONE;
  protected readonly outcomeLabel = OUTCOME_LABEL;
  protected readonly outcomeTone = OUTCOME_TONE;

  protected readonly parts = computed(() => {
    const d = this.detail();
    return d ? [{ name: 'Contribuciones musculares', v: d.contributionSet }, { name: 'Prioridades', v: d.priorityModel }, { name: 'Regla de selección', v: d.selectionRule }] : [];
  });
  protected readonly operation = computed(() => {
    const d = this.detail();
    return d ? operationFor(d.summary.state) : null;
  });
  protected readonly blockers = computed(() => {
    const d = this.detail();
    return d ? activationBlockers(d, this.overview()) : [];
  });
  protected readonly reference = computed(() => {
    const d = this.detail();
    const o = this.overview();
    if (!d) return [];
    return [
      { label: 'Va a cambiar', value: `la configuración en vigor pasa de ${o?.activeConfigId ?? '—'} a ${d.summary.configId}` },
      { label: 'Configuración de referencia', value: `${o?.activeConfigId ?? '—'} (la que el servidor espera que esté en vigor)` },
      { label: 'Hash del manifiesto revisado', value: d.summary.configHash, hash: true },
      { label: 'Contribuciones / prioridades', value: `versión ${d.contributionSet.version} (${d.contributionSet.contentHash.slice(0, 12)}…) / versión ${d.priorityModel.version} (${d.priorityModel.contentHash.slice(0, 12)}…)` }
    ];
  });

  constructor() { void this.load(); }

  protected kind(kind: string): string { return label(KIND_LABEL, kind); }
  protected op(operation: string): string { return label(OPERATION_LABEL, operation); }
  protected when(iso: string): string { return formatUiDateTime(iso); }

  private async load(): Promise<void> {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    try {
      const [detail, overview] = await Promise.all([this.api.config(id), this.api.overview()]);
      this.detail.set(detail);
      this.overview.set(overview);
      this.panel?.reset();
    } catch (e) { this.error.set(errorMessage(e)); }
  }

  protected async run(submit: OperationSubmit): Promise<void> {
    const d = this.detail();
    const o = this.overview();
    const kind = this.operation();
    if (!d || !o || o.activeConfigId === null || kind === null || this.busy()) return;
    this.busy.set(true);
    this.opError.set('');
    this.result.set(null);
    try {
      const request = { configId: d.summary.configId, manifestHash: d.summary.configHash, expectedActiveConfigId: o.activeConfigId, activationId: submit.requestId, reason: submit.reason, reference: submit.reference };
      const proof = { password: submit.password, code: submit.code };
      const report = kind === 'activate' ? await this.api.activate(request, proof, submit.execute) : await this.api.rollback(request, proof, submit.execute);
      this.result.set(report);
      if (report.executed) await this.load();
    } catch (e) { this.opError.set(errorMessage(e)); } finally { this.busy.set(false); }
  }
}
