import { Component, ViewEncapsulation, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { UiBadgeComponent } from '../../shared/ui/ui-badge.component';
import { UiButtonComponent } from '../../shared/ui/ui-button.component';
import { UiTableComponent } from '../../shared/ui/ui-table.component';
import { errorMessage } from '../../core/api-error';
import { formatUiDateTime } from '../../core/ui-format';
import { EngineApi } from './engine.api';
import type { AuditEventView, AuditPage, AuditQuery } from './engine.models';
import { COMPONENT_LABEL, OPERATION_LABEL, OUTCOME_LABEL, OUTCOME_TONE, label } from './engine.logic';

/**
 * The governance audit: every operation that publishes, activates or returns to a configuration, and the attempts that were refused, with who asked and how it ended.
 * It is read-only: the screen has no way to change or remove an event, and neither has the server's application or its database.
 */
@Component({
  selector: 'trazo-engine-audit',
  standalone: true,
  imports: [FormsModule, UiBadgeComponent, UiButtonComponent, UiTableComponent],
  encapsulation: ViewEncapsulation.None,
  template: `
    <form class="eng-filters" (ngSubmit)="search()">
      <label>Operación<select name="operation" [ngModel]="operation()" (ngModelChange)="operation.set($event)"><option value="">Todas</option>@for (o of operations; track o) { <option [value]="o">{{ opLabel(o) }}</option> }</select></label>
      <label>Componente<select name="component" [ngModel]="component()" (ngModelChange)="component.set($event)"><option value="">Todos</option>@for (c of components; track c) { <option [value]="c">{{ compLabel(c) }}</option> }</select></label>
      <label>Resultado<select name="outcome" [ngModel]="outcome()" (ngModelChange)="outcome.set($event)"><option value="">Todos</option>@for (o of outcomes; track o) { <option [value]="o">{{ outcomeLabel[o] }}</option> }</select></label>
      <label>Configuración<input type="number" name="configId" min="1" [ngModel]="configId()" (ngModelChange)="configId.set($event)"></label>
      <label>Actor (id)<input type="text" name="actor" [ngModel]="actor()" (ngModelChange)="actor.set($event)" placeholder="identificador de la cuenta"></label>
      <label>Desde<input type="date" name="from" [ngModel]="from()" (ngModelChange)="from.set($event)"></label>
      <label>Hasta<input type="date" name="to" [ngModel]="to()" (ngModelChange)="to.set($event)"></label>
      <trazo-button variant="primary" type="submit" [loading]="loading()">Filtrar</trazo-button>
      <trazo-button variant="ghost" type="button" (pressed)="clear()">Limpiar</trazo-button>
    </form>
    @if (error()) { <p class="eng-error" role="alert">{{ error() }}</p> }
    @if (page(); as p) {
      <p class="eng-note">{{ p.total }} evento(s). Los eventos no se pueden editar ni eliminar desde el panel.</p>
      <trazo-table tableClass="eng-table">
        <thead><tr><th>Cuándo</th><th>Actor</th><th>Operación</th><th>Componente</th><th>Configuración</th><th>Resultado</th><th></th></tr></thead>
        <tbody>
          @for (e of p.items; track e.eventId) {
            <tr>
              <td>{{ when(e.occurredAt) }}</td><td>{{ e.actorEmail ?? e.actorRole }}</td><td>{{ opLabel(e.operation) }}</td><td>{{ compLabel(e.component) }}</td>
              <td>{{ e.configId ?? '—' }}@if (e.previousConfigId) { <span class="eng-muted"> (desde {{ e.previousConfigId }})</span> }</td>
              <td><trazo-badge [tone]="tone[e.outcome]">{{ outcomeLabel[e.outcome] }}</trazo-badge></td>
              <td><trazo-button variant="ghost" type="button" (pressed)="open(e)">{{ selected()?.eventId === e.eventId ? 'Cerrar' : 'Detalle' }}</trazo-button></td>
            </tr>
            @if (selected()?.eventId === e.eventId) {
              <tr class="eng-detail-row"><td colspan="7">
                <dl class="eng-facts">
                  <dt>Id del evento</dt><dd class="eng-hash">{{ e.eventId }}</dd>
                  <dt>Actor</dt><dd>{{ e.actorEmail ?? '—' }} · {{ e.actorUserId ?? 'sin identificar' }} · rol {{ e.actorRole }}</dd>
                  <dt>Prueba aceptada</dt><dd>{{ proof(e.proofKind) }}</dd>
                  <dt>Motivo de rechazo</dt><dd>{{ e.rejectionReason || '—' }}</dd>
                  <dt>Referencia escrita</dt><dd>{{ e.reference || '—' }}</dd>
                  <dt>Correlación con el registro de la aplicación</dt><dd class="eng-hash">{{ e.correlationId }}</dd>
                  @for (h of hashes(e); track h[0]) { <dt>Hash {{ h[0] }}</dt><dd class="eng-hash">{{ h[1] }}</dd> }
                </dl>
              </td></tr>
            }
          } @empty { <tr><td colspan="7" class="eng-muted">No hay eventos con estos filtros.</td></tr> }
        </tbody>
      </trazo-table>
      <div class="eng-actions">
        <trazo-button variant="secondary" type="button" [disabled]="p.page <= 1 || loading()" (pressed)="go(p.page - 1)">Anterior</trazo-button>
        <span class="eng-muted">Página {{ p.page }} de {{ pages() }}</span>
        <trazo-button variant="secondary" type="button" [disabled]="p.page >= pages() || loading()" (pressed)="go(p.page + 1)">Siguiente</trazo-button>
      </div>
    }
  `
})
export class EngineAuditPage {
  private readonly api = inject(EngineApi);
  private readonly route = inject(ActivatedRoute);
  protected readonly operations = Object.keys(OPERATION_LABEL);
  protected readonly components = Object.keys(COMPONENT_LABEL).filter(c => c !== 'contribution_set' && c !== 'priority_model' && c !== 'selection_rule');
  protected readonly outcomes = Object.keys(OUTCOME_LABEL) as (keyof typeof OUTCOME_LABEL)[];
  protected readonly outcomeLabel = OUTCOME_LABEL;
  protected readonly tone = OUTCOME_TONE;

  protected readonly operation = signal('');
  protected readonly component = signal('');
  protected readonly outcome = signal('');
  protected readonly configId = signal<number | null>(null);
  protected readonly actor = signal('');
  protected readonly from = signal('');
  protected readonly to = signal('');
  protected readonly page = signal<AuditPage | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly selected = signal<AuditEventView | null>(null);
  protected readonly pages = computed(() => { const p = this.page(); return p ? Math.max(1, Math.ceil(p.total / p.pageSize)) : 1; });

  constructor() {
    const config = Number(this.route.snapshot.queryParamMap.get('configId'));
    if (config > 0) this.configId.set(config);
    void this.load(1);
  }

  protected opLabel(key: string): string { return label(OPERATION_LABEL, key); }
  protected compLabel(key: string): string { return label(COMPONENT_LABEL, key); }
  protected when(iso: string): string { return formatUiDateTime(iso); }
  protected proof(kind: string): string { return kind === 'none' ? 'ninguna (la petición se rechazó antes de aceptar una prueba, o es una validación de solo lectura)' : kind === 'password+totp' ? 'contraseña y código de un solo uso' : kind === 'google+totp' ? 'cuenta de Google y código de un solo uso' : kind; }
  protected hashes(e: AuditEventView): [string, string][] { return Object.entries(e.hashes); }

  /** The query the filters stand for. Dates are whole days in UTC: from the start of the first to the end of the last. */
  protected query(page: number): AuditQuery {
    return {
      operation: this.operation() || undefined, component: this.component() || undefined, outcome: this.outcome() || undefined, configId: this.configId() || undefined,
      actor: this.actor().trim() || undefined, from: this.from() ? `${this.from()}T00:00:00Z` : undefined, to: this.to() ? `${this.to()}T23:59:59Z` : undefined, page, pageSize: 25
    };
  }

  protected search(): Promise<void> { return this.load(1); }
  protected go(page: number): Promise<void> { return this.load(page); }
  protected clear(): void {
    this.operation.set(''); this.component.set(''); this.outcome.set(''); this.configId.set(null); this.actor.set(''); this.from.set(''); this.to.set('');
    void this.load(1);
  }

  protected open(e: AuditEventView): void { this.selected.set(this.selected()?.eventId === e.eventId ? null : e); }

  private async load(page: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.selected.set(null);
    try { this.page.set(await this.api.audit(this.query(page))); } catch (e) { this.error.set(errorMessage(e)); } finally { this.loading.set(false); }
  }
}
