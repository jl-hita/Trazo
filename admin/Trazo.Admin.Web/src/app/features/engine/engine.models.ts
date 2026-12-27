/** Contracts of the engine governance API (/api/v1/admin/engine-config). The server decides every state and every verdict; these types only describe what it sends. */

export type ConfigState = 'active' | 'historical' | 'sealed';
export type ProposalState = 'draft' | 'validated' | 'sealed' | 'rejected';
export type AuditOutcome = 'executed' | 'rehearsed' | 'refused' | 'validated' | 'not_valid';

export interface OperatorCapabilities { operationsEnabled: boolean; twoFactorEnabled: boolean; blockers: string[]; canOperate: boolean }

export interface ConfigSummary {
  configId: number; changeKind: string; state: ConfigState; parentConfigId: number | null; contributionSet: number; priorityModel: number; selectionRule: number;
  configHash: string; createdAt: string; authorRole: string; note: string; activationCount: number; lastActivatedAt: string | null;
}

export interface ComponentVersion { version: number; contentHash: string; parentVersion: number | null; basis: string; publishedAt: string; note: string; provenance: string | null }
export interface IntegrityCheck { name: string; stored: string; recomputed: string; ok: boolean }
export interface ActivationView { activationId: string; scope: string; activatedAt: string; actorRole: string; reason: string; shadow: boolean }

export interface AuditEventView {
  eventId: string; occurredAt: string; operation: string; component: string; actorUserId: string | null; actorEmail: string | null; actorRole: string; proofKind: string;
  configId: number | null; previousConfigId: number | null; hashes: Record<string, string>; outcome: AuditOutcome; rejectionReason: string; reference: string; correlationId: string;
}

export interface ConfigDetail {
  summary: ConfigSummary; relationToActive: string; contributionSet: ComponentVersion; priorityModel: ComponentVersion; selectionRule: ComponentVersion;
  integrity: IntegrityCheck[]; resolvesInEngine: boolean; resolutionFailure: string | null; activations: ActivationView[]; audit: AuditEventView[]; limitations: string[];
}

export interface ExerciseDelta { id: string; from: string; to: string }
export interface ComponentComparison {
  component: string; fromVersion: number; toVersion: number; fromHash: string; toHash: string; identical: boolean; added: string[]; removed: string[];
  changed: ExerciseDelta[]; unchangedCount: number; truncated: boolean;
}
export interface ConfigComparison {
  from: ConfigSummary; to: ConfigSummary; contributionSet: ComponentComparison; priorityModel: ComponentComparison; liftSpecificity: ComponentComparison;
  objectiveSectionChanged: boolean; selectionRuleChanged: boolean; ruleParameterChanges: ExerciseDelta[]; invariants: string[]; limitations: string[];
}

export interface ProposalExercise { id: string; isActive: boolean; priority: number; liftSpecificity: string; contributions: Record<string, string> }
export interface ProposalView {
  additionId: string; declarationHash: string; basis: string; state: ProposalState; configId: number | null; configState: ConfigState | null; entries: ProposalExercise[];
  lastOutcome: AuditOutcome | null; lastOutcomeAt: string | null; blockers: string[];
}

export interface ComponentOverview { component: string; activeVersion: number | null; latestVersion: number; versions: number; lifecycle: string }
export interface EngineOverview {
  activeConfigId: number | null; source: string; activatedAt: string | null; activatedByRole: string | null; activatedByUserId: string | null; activatedByEmail: string | null;
  activationReason: string | null; components: ComponentOverview[]; catalogItems: number; catalogActive: number; activeCovered: number; activeNotCovered: string[];
  configCount: number; sealedNotActivated: number; capabilities: OperatorCapabilities; findings: string[];
}

export interface AuditPage { total: number; page: number; pageSize: number; items: AuditEventView[] }
export interface AuditQuery { actor?: string; from?: string; to?: string; operation?: string; component?: string; configId?: number | null; outcome?: string; page?: number; pageSize?: number }

export interface EngineOperationReport {
  operation: string; accepted: boolean; executed: boolean; findings: string[]; manifest: Record<string, unknown> | null; manifestHash: string | null; details: Record<string, string>;
}

export interface ProofInput { password: string; code: string }
