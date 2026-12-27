import type { AuditOutcome, ConfigDetail, ConfigState, EngineOperationReport, EngineOverview, ProposalState, ProposalView } from './engine.models';
import type { UiBadgeTone } from '../../shared/ui/ui-badge.component';

/** The words of each state. "Sealed" and "published" are one act in the backend (rows written once and never changed): what separates them from "active" is the activation log. */
export const CONFIG_STATE_LABEL: Record<ConfigState, string> = { active: 'Activa', historical: 'Histórica', sealed: 'Sellada y publicada, sin activar' };
export const PROPOSAL_STATE_LABEL: Record<ProposalState, string> = { draft: 'Borrador', validated: 'Validada', sealed: 'Sellada y publicada', rejected: 'Rechazada' };
export const CONFIG_STATE_TONE: Record<ConfigState, UiBadgeTone> = { active: 'success', historical: 'neutral', sealed: 'info' };
export const PROPOSAL_STATE_TONE: Record<ProposalState, UiBadgeTone> = { draft: 'neutral', validated: 'info', sealed: 'success', rejected: 'danger' };

export const OUTCOME_LABEL: Record<AuditOutcome, string> = {
  executed: 'Ejecutada', rehearsed: 'Ensayada (sin escribir)', refused: 'Rechazada', validated: 'Validación correcta', not_valid: 'Validación no superada'
};
export const OUTCOME_TONE: Record<AuditOutcome, UiBadgeTone> = { executed: 'success', rehearsed: 'info', refused: 'danger', validated: 'info', not_valid: 'warning' };

export const OPERATION_LABEL: Record<string, string> = {
  validate: 'Validar configuración', validate_catalog_addition: 'Validar ampliación de catálogo', publish: 'Publicar', publish_catalog_addition: 'Publicar ampliación de catálogo',
  activate: 'Activar', rollback: 'Volver a una configuración anterior'
};
export const COMPONENT_LABEL: Record<string, string> = {
  configuration: 'Configuración', catalog: 'Catálogo de ejercicios', contribution_set: 'Contribuciones musculares', priority_model: 'Prioridades', selection_rule: 'Regla de selección'
};
export const KIND_LABEL: Record<string, string> = {
  legacy: 'Configuración original', selection: 'Regla de selección', priorities: 'Prioridades', coefficients: 'Coeficientes', catalog_addition: 'Ampliación de catálogo'
};

export const label = (map: Record<string, string>, key: string): string => map[key] ?? key;

/** The operation a configuration admits from the panel: a published one is activated, a historical one is returned to, the active one admits none. */
export function operationFor(state: ConfigState): 'activate' | 'rollback' | null {
  return state === 'sealed' ? 'activate' : state === 'historical' ? 'rollback' : null;
}

/**
 * Why the panel does not offer the operation for a configuration. It is advice so that nobody types a proof for something that will be refused: the server repeats
 * every one of these checks (and more) and its answer is the only verdict.
 */
export function activationBlockers(detail: ConfigDetail, overview: EngineOverview | null): string[] {
  const reasons: string[] = [];
  if (overview === null) return ['No se ha podido leer la configuración que está en vigor: recarga la página.'];
  reasons.push(...overview.capabilities.blockers);
  if (operationFor(detail.summary.state) === null) reasons.push('Esta configuración ya es la que está en vigor.');
  if (overview.activeConfigId === null) reasons.push('No hay configuración en vigor: el servidor no admite una petición sin referencia.');
  if (detail.integrity.some(c => !c.ok)) reasons.push('Falla la comprobación de integridad de los hashes almacenados.');
  if (!detail.resolvesInEngine) reasons.push('El motor no puede resolver esta configuración' + (detail.resolutionFailure ? `: ${detail.resolutionFailure}` : '.'));
  return reasons;
}

/** The three hashes a publication is bound to, read from the validation the server just did. */
export interface ReviewedHashes { parentSet: string; parentModel: string; manifest: string }

export function reviewedFrom(report: EngineOperationReport | null): ReviewedHashes | null {
  if (!report?.accepted || !report.manifestHash) return null;
  const set = report.details['parentSetHash'];
  const model = report.details['parentModelHash'];
  return set && model ? { parentSet: set, parentModel: model, manifest: report.manifestHash } : null;
}

/** Why a proposal cannot be published from here now. Publishing needs a validation the server accepted in this very view, so what is shown is what is bound. */
export function publishBlockers(proposal: ProposalView, validation: EngineOperationReport | null): string[] {
  const reasons = [...proposal.blockers];
  if (proposal.state === 'sealed') return reasons;
  if (validation === null) reasons.push('Valida primero la propuesta: la publicación va ligada a los hashes que muestre esa validación.');
  else if (reviewedFrom(validation) === null) reasons.push('La última validación no fue aceptada por el servidor: corrige lo que indica antes de publicar.');
  return reasons;
}

export function newRequestId(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(12));
  return 'panel-' + Array.from(bytes, b => b.toString(16).padStart(2, '0')).join('');
}

export const shortHash = (hash: string | null | undefined): string => (hash ? hash.slice(0, 12) : '—');
