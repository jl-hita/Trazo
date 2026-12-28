import { Component, EventEmitter, Input, Output, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { UiButtonComponent } from '../../shared/ui/ui-button.component';
import { UiBadgeComponent } from '../../shared/ui/ui-badge.component';
import type { EngineOperationReport } from './engine.models';
import { newRequestId } from './engine.logic';

export interface OperationSubmit { execute: boolean; password: string; code: string; reason: string; reference: string; requestId: string }

/**
 * The confirmation of one writing operation: what changes, the reference it is built on, the hashes that were reviewed, the proof for THIS request and a typed word.
 * It never decides anything. When the parent says the operation is blocked it shows why and offers nothing; when it is not, the server still checks every
 * condition and its answer (accepted or not, executed or not, with the findings) is shown as it comes. The password and the code are cleared after every attempt.
 */
@Component({
  selector: 'trazo-engine-operation-panel',
  standalone: true,
  imports: [FormsModule, UiButtonComponent, UiBadgeComponent],
  template: `
    <section class="eng-panel" [attr.data-kind]="kind" [attr.aria-label]="title">
      <h3>{{ title }}</h3>
      <p class="eng-note">{{ consequence }}</p>
      @if (reference.length) {
        <dl class="eng-facts">
          @for (fact of reference; track fact.label) { <dt>{{ fact.label }}</dt><dd [class.eng-hash]="fact.hash">{{ fact.value }}</dd> }
        </dl>
      }
      @if (blockers.length) {
        <div class="eng-blocked" role="status">
          <b>No disponible ahora</b>
          <ul>@for (reason of blockers; track reason) { <li>{{ reason }}</li> }</ul>
        </div>
      } @else {
        <label class="eng-check"><input type="checkbox" [ngModel]="reviewed()" (ngModelChange)="reviewed.set($event)" name="reviewed"> {{ reviewLabel }}</label>
        @if (needsReason) {
          <label class="eng-field">Motivo (queda en el registro)<input type="text" [ngModel]="reason()" (ngModelChange)="reason.set($event)" name="reason" maxlength="200" autocomplete="off"></label>
          <label class="eng-field">Referencia opcional (decisión, incidencia)<input type="text" [ngModel]="referenceText()" (ngModelChange)="referenceText.set($event)" name="reference" maxlength="200" autocomplete="off"></label>
        }
        <p class="eng-note eng-privacy-note">El motivo y la referencia se guardan sin posibilidad de borrarlos, aunque se elimine tu cuenta. No escribas datos personales (nombres, correos, teléfonos): los correos se eliminan automáticamente, el resto no se puede detectar.</p>
        <label class="eng-field">Contraseña de tu cuenta<input type="password" [ngModel]="password()" (ngModelChange)="password.set($event)" name="password" autocomplete="current-password"></label>
        <label class="eng-field">Código de verificación en dos pasos (de un solo uso)<input type="text" [ngModel]="code()" (ngModelChange)="code.set($event)" name="code" inputmode="text" autocomplete="one-time-code"></label>
        <label class="eng-field">Escribe <b>{{ word }}</b> para confirmar<input type="text" [ngModel]="typed()" (ngModelChange)="typed.set($event)" name="typed" autocomplete="off"></label>
        <p class="eng-note">Cada envío consume un código nuevo. El servidor vuelve a comprobar permisos, segundo factor, hashes y estado, y puede rechazar la operación aunque esta pantalla la haya dejado enviar.</p>
        <div class="eng-actions">
          <trazo-button variant="secondary" type="button" [disabled]="!ready() || busy" (pressed)="send(false)">Comprobar sin aplicar</trazo-button>
          <trazo-button [variant]="kind === 'activate' || kind === 'rollback' ? 'danger' : 'primary'" type="button" [disabled]="!ready() || busy" [loading]="busy" (pressed)="send(true)">{{ actionLabel }}</trazo-button>
        </div>
      }
      @if (error) { <p class="eng-error" role="alert">{{ error }}</p> }
      @if (result; as r) {
        <div class="eng-result" role="status" [attr.data-executed]="r.executed">
          <trazo-badge [tone]="r.executed ? 'success' : r.accepted ? 'info' : 'danger'">{{ r.executed ? 'Ejecutada' : r.accepted ? 'Aceptada, no aplicada' : 'Rechazada por el servidor' }}</trazo-badge>
          @if (r.findings.length) { <ul>@for (f of r.findings; track f) { <li>{{ f }}</li> }</ul> }
        </div>
      }
    </section>
  `
})
export class EngineOperationPanelComponent {
  @Input({ required: true }) kind: 'publish' | 'activate' | 'rollback' = 'activate';
  @Input({ required: true }) title = '';
  @Input({ required: true }) consequence = '';
  @Input({ required: true }) actionLabel = '';
  @Input({ required: true }) word = '';
  @Input() reviewLabel = 'He revisado la configuración de referencia y los hashes que se muestran.';
  @Input() reference: { label: string; value: string; hash?: boolean }[] = [];
  @Input() blockers: string[] = [];
  @Input() needsReason = false;
  @Input() busy = false;
  @Input() result: EngineOperationReport | null = null;
  @Input() error = '';
  @Output() submitted = new EventEmitter<OperationSubmit>();

  protected readonly reviewed = signal(false);
  protected readonly password = signal('');
  protected readonly code = signal('');
  protected readonly typed = signal('');
  protected readonly reason = signal('');
  protected readonly referenceText = signal('');
  /** One id per intention: a repeated submit of the same operation carries the same id, so the server recognises it instead of applying it twice. */
  private requestId = newRequestId();

  protected readonly ready = computed(() =>
    this.reviewed() && this.password().length > 0 && this.code().trim().length >= 6 && this.typed().trim() === this.word && (!this.needsReason || this.reason().trim().length >= 10));

  protected send(execute: boolean): void {
    if (!this.ready()) return;
    this.submitted.emit({ execute, password: this.password(), code: this.code().trim(), reason: this.reason().trim(), reference: this.referenceText().trim(), requestId: this.requestId });
    this.password.set('');
    this.code.set('');
    // A rehearsal does not use up the id; an executed attempt does, and a new intention gets a new one.
    if (execute) this.requestId = newRequestId();
  }

  /** Called by the parent when the screen data changed under the person (a reload): the review has to be made again. */
  reset(): void {
    this.reviewed.set(false);
    this.typed.set('');
    this.password.set('');
    this.code.set('');
  }
}
