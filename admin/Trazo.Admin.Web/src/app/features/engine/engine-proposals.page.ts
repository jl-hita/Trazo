import { Component, ViewEncapsulation, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { UiBadgeComponent } from '../../shared/ui/ui-badge.component';
import { UiButtonComponent } from '../../shared/ui/ui-button.component';
import { UiTableComponent } from '../../shared/ui/ui-table.component';
import { errorMessage } from '../../core/api-error';
import { formatUiDateTime } from '../../core/ui-format';
import { EngineApi } from './engine.api';
import type { EngineOperationReport, ProposalView } from './engine.models';
import { CONFIG_STATE_LABEL, OUTCOME_LABEL, PROPOSAL_STATE_LABEL, PROPOSAL_STATE_TONE, publishBlockers, reviewedFrom } from './engine.logic';
import { EngineOperationPanelComponent, type OperationSubmit } from './engine-operation-panel.component';

/**
 * Proposals: reviewed declarations of catalog additions shipped with the code. The guided flow is validate (server), read the differences and hashes, then publish
 * bound to exactly the hashes that validation showed. Publishing seals the content and activates nothing; activation is its own operation on the configuration.
 */
@Component({
  selector: 'trazo-engine-proposals',
  standalone: true,
  imports: [RouterLink, UiBadgeComponent, UiButtonComponent, UiTableComponent, EngineOperationPanelComponent],
  encapsulation: ViewEncapsulation.None,
  template: `
    @if (error()) { <p class="eng-error" role="alert">{{ error() }}</p> }
    <p class="eng-note">Una ampliación de catálogo añade ejercicios sin cambiar nada de lo que ya existe. La propuesta no es una configuración hasta que se publica; hasta entonces solo existe su declaración revisada.</p>
    @for (p of proposals(); track p.additionId) {
      <section class="eng-card" [attr.data-state]="p.state">
        <h2>{{ p.additionId }} <trazo-badge [tone]="tone[p.state]">{{ states[p.state] }}</trazo-badge></h2>
        <dl class="eng-facts">
          <dt>Hash de la declaración</dt><dd class="eng-hash">{{ p.declarationHash }}</dd>
          <dt>Último resultado en la auditoría</dt><dd>{{ p.lastOutcome ? outcomes[p.lastOutcome] + (p.lastOutcomeAt ? ' · ' + when(p.lastOutcomeAt) : '') : 'ninguno: nunca se ha validado' }}</dd>
          @if (p.configId) { <dt>Configuración creada</dt><dd><a [routerLink]="['/engine/configs', p.configId]">{{ p.configId }}</a> ({{ p.configState ? configStates[p.configState] : '' }})</dd> }
        </dl>
        <trazo-table tableClass="eng-table">
          <thead><tr><th>Ejercicio</th><th>Activo</th><th class="num">Prioridad</th><th>Especificidad de levantamiento</th><th>Contribuciones declaradas</th></tr></thead>
          <tbody>@for (e of p.entries; track e.id) {
            <tr><td>{{ e.id }}</td><td>{{ e.isActive ? 'sí' : 'no (nunca se exige cubrirlo)' }}</td><td class="num">{{ e.priority }}</td><td>{{ e.liftSpecificity }}</td><td>{{ contributions(e.contributions) }}</td></tr>
          }</tbody>
        </trazo-table>

        <div class="eng-actions">
          <trazo-button variant="secondary" type="button" [loading]="validating() === p.additionId" (pressed)="validate(p)">Validar en el servidor</trazo-button>
        </div>
        @if (validation(p.additionId); as v) {
          <div class="eng-result" role="status">
            <trazo-badge [tone]="v.accepted ? 'success' : 'danger'">{{ v.accepted ? 'El servidor la acepta' : 'El servidor la rechaza' }}</trazo-badge>
            @if (v.findings.length) { <ul>@for (f of v.findings; track f) { <li>{{ f }}</li> }</ul> }
            <dl class="eng-facts">
              <dt>Ejercicios que añade</dt><dd>{{ v.details['added'] }}</dd>
              <dt>Configuración antecesora</dt><dd>{{ v.details['parentConfigId'] }}</dd>
              <dt>Hash del conjunto padre</dt><dd class="eng-hash">{{ v.details['parentSetHash'] }}</dd>
              <dt>Hash del modelo padre</dt><dd class="eng-hash">{{ v.details['parentModelHash'] }}</dd>
              <dt>Hash del conjunto nuevo</dt><dd class="eng-hash">{{ v.details['setHash'] }}</dd>
              <dt>Hash del modelo nuevo</dt><dd class="eng-hash">{{ v.details['modelHash'] }}</dd>
              <dt>Hash del manifiesto</dt><dd class="eng-hash">{{ v.manifestHash }}</dd>
              <dt>Ya publicada</dt><dd>{{ v.details['alreadyPublished'] }}</dd>
            </dl>
            @if (p.configId) { <p><a routerLink="/engine/compare" [queryParams]="{ from: v.details['parentConfigId'], to: p.configId }">Comparar con su antecesora</a></p> }
            @else { <p class="eng-note">La comparación detallada con la antecesora estará disponible cuando la propuesta esté publicada.</p> }
            <p class="eng-note">Límites de lo medido: esta validación comprueba el contenido y los invariantes. El efecto sobre los planes se mide con una comparación en sombra sin conexión sobre perfiles sintéticos; no es una observación de usuarios reales.</p>
          </div>
        }
        @if (p.state !== 'sealed') {
          <trazo-engine-operation-panel kind="publish" title="Publicar (sellar) esta propuesta"
            consequence="Escribe de forma inmutable el conjunto, el modelo y el manifiesto nuevos en una sola transacción. No activa nada: el motor sigue usando la configuración en vigor hasta que actives la nueva."
            actionLabel="Publicar sin activar" word="PUBLICAR" reviewLabel="He revisado los tres hashes de la validación (conjunto padre, modelo padre y manifiesto) y que solo se añaden los ejercicios indicados."
            [reference]="reviewedFacts(p.additionId)" [blockers]="blockers(p)" [busy]="busy() === p.additionId" [result]="published(p.additionId)" [error]="opError(p.additionId)" (submitted)="publish(p, $event)" />
        }
      </section>
    } @empty { @if (!error()) { <p class="eng-muted">No hay propuestas declaradas en esta versión.</p> } }
  `
})
export class EngineProposalsPage {
  private readonly api = inject(EngineApi);
  protected readonly proposals = signal<ProposalView[]>([]);
  protected readonly error = signal('');
  protected readonly validating = signal('');
  protected readonly busy = signal('');
  private readonly validations = signal<Record<string, EngineOperationReport>>({});
  private readonly results = signal<Record<string, EngineOperationReport>>({});
  private readonly errors = signal<Record<string, string>>({});
  protected readonly states = PROPOSAL_STATE_LABEL;
  protected readonly tone = PROPOSAL_STATE_TONE;
  protected readonly outcomes = OUTCOME_LABEL;
  protected readonly configStates = CONFIG_STATE_LABEL;
  protected readonly hasProposals = computed(() => this.proposals().length > 0);

  constructor() { void this.load(); }

  protected when(iso: string): string { return formatUiDateTime(iso); }
  protected contributions(map: Record<string, string>): string { return Object.entries(map).map(([muscle, value]) => `${muscle} ${value}`).join(', '); }
  protected validation(id: string): EngineOperationReport | null { return this.validations()[id] ?? null; }
  protected published(id: string): EngineOperationReport | null { return this.results()[id] ?? null; }
  protected opError(id: string): string { return this.errors()[id] ?? ''; }
  protected blockers(p: ProposalView): string[] { return publishBlockers(p, this.validation(p.additionId)); }

  protected reviewedFacts(id: string): { label: string; value: string; hash?: boolean }[] {
    const reviewed = reviewedFrom(this.validation(id));
    return reviewed
      ? [{ label: 'Hash del conjunto padre', value: reviewed.parentSet, hash: true }, { label: 'Hash del modelo padre', value: reviewed.parentModel, hash: true }, { label: 'Hash del manifiesto', value: reviewed.manifest, hash: true }]
      : [];
  }

  private async load(): Promise<void> {
    try { this.proposals.set(await this.api.proposals()); } catch (e) { this.error.set(errorMessage(e)); }
  }

  protected async validate(p: ProposalView): Promise<void> {
    this.validating.set(p.additionId);
    this.error.set('');
    try {
      const report = await this.api.validateAddition(p.additionId);
      this.validations.update(v => ({ ...v, [p.additionId]: report }));
      await this.load();
    } catch (e) { this.error.set(errorMessage(e)); } finally { this.validating.set(''); }
  }

  protected async publish(p: ProposalView, submit: OperationSubmit): Promise<void> {
    const reviewed = reviewedFrom(this.validation(p.additionId));
    if (!reviewed || this.busy()) return;
    this.busy.set(p.additionId);
    this.errors.update(e => ({ ...e, [p.additionId]: '' }));
    try {
      const report = await this.api.publishAddition(p.additionId, reviewed, { password: submit.password, code: submit.code }, submit.execute);
      this.results.update(r => ({ ...r, [p.additionId]: report }));
      if (report.executed) await this.load();
    } catch (e) { this.errors.update(x => ({ ...x, [p.additionId]: errorMessage(e) })); } finally { this.busy.set(''); }
  }
}
