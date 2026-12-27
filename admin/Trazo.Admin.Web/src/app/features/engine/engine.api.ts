import { Injectable, inject } from '@angular/core';
import { HttpParams } from '@angular/common/http';
import { ApiHttpClient } from '../../core/api-http.client';
import type {
  AuditEventView, AuditPage, AuditQuery, ConfigComparison, ConfigDetail, ConfigSummary, EngineOperationReport, EngineOverview, ProofInput, ProposalView
} from './engine.models';

const BASE = '/api/v1/admin/engine-config';

/**
 * Typed access to the engine governance API. It only transports: validity, state, permissions and every hash check are decided by the server, and each writing call
 * carries a proof for that one request (the password and a one-use code), never a flag the screen could set by itself.
 */
@Injectable({ providedIn: 'root' })
export class EngineApi {
  private readonly http = inject(ApiHttpClient);

  overview(): Promise<EngineOverview> { return this.http.get<EngineOverview>(`${BASE}/overview`); }
  configs(): Promise<ConfigSummary[]> { return this.http.get<ConfigSummary[]>(`${BASE}/configs`); }
  config(id: number): Promise<ConfigDetail> { return this.http.get<ConfigDetail>(`${BASE}/configs/${id}`); }
  compare(from: number, to: number): Promise<ConfigComparison> {
    return this.http.get<ConfigComparison>(`${BASE}/compare`, { params: new HttpParams().set('from', from).set('to', to) });
  }
  proposals(): Promise<ProposalView[]> { return this.http.get<ProposalView[]>(`${BASE}/proposals`); }

  audit(query: AuditQuery): Promise<AuditPage> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) if (value !== undefined && value !== null && value !== '') params = params.set(key, String(value));
    return this.http.get<AuditPage>(`${BASE}/audit`, { params });
  }
  auditEvent(eventId: string): Promise<AuditEventView> { return this.http.get<AuditEventView>(`${BASE}/audit/${encodeURIComponent(eventId)}`); }

  /** Read-only: the server builds the content, applies its rules and answers; nothing is written. */
  validateAddition(additionId: string): Promise<EngineOperationReport> { return this.http.post<EngineOperationReport>(`${BASE}/catalog-addition/validate`, { additionId }); }

  /** Seals and publishes the proposal (writes immutable rows) and activates nothing. The three hashes are the ones the person reviewed. */
  publishAddition(additionId: string, reviewed: { parentSet: string; parentModel: string; manifest: string }, proof: ProofInput, execute: boolean): Promise<EngineOperationReport> {
    return this.http.post<EngineOperationReport>(`${BASE}/catalog-addition/publish`, {
      additionId, expectedParentSetHash: reviewed.parentSet, expectedParentModelHash: reviewed.parentModel, expectedManifestHash: reviewed.manifest, execute, proof
    });
  }

  /** Puts a published configuration in force. A separate operation from publishing, with its own proof and its own request id (a repeat of the same id is recognised, not applied twice). */
  activate(request: ActivationInput, proof: ProofInput, execute: boolean): Promise<EngineOperationReport> {
    return this.http.post<EngineOperationReport>(`${BASE}/activate`, { ...body(request), execute, proof });
  }

  /** Goes back to an earlier configuration: a new line of the activation log, never an edit of an old one. */
  rollback(request: ActivationInput, proof: ProofInput, execute: boolean): Promise<EngineOperationReport> {
    return this.http.post<EngineOperationReport>(`${BASE}/rollback`, { ...body(request), toPrevious: false, execute, proof });
  }
}

export interface ActivationInput { configId: number; manifestHash: string; expectedActiveConfigId: number; activationId: string; reason: string; reference: string }

function body(r: ActivationInput) {
  return { configId: r.configId, manifestHash: r.manifestHash, expectedActiveConfigId: r.expectedActiveConfigId, activationId: r.activationId, reason: r.reason, reference: r.reference };
}
