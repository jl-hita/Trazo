import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { EngineApi } from './engine.api';
import type { AuditPage, ConfigDetail, ConfigSummary, EngineOperationReport, EngineOverview, ProposalView } from './engine.models';
import { activationBlockers, operationFor, publishBlockers, reviewedFrom } from './engine.logic';
import { EngineConfigDetailPage } from './engine-config-detail.page';
import { EngineAuditPage } from './engine-audit.page';
import { EngineProposalsPage } from './engine-proposals.page';
import { EngineOverviewPage } from './engine-overview.page';
import { EngineComparePage } from './engine-compare.page';

const HASH = 'a'.repeat(64);
const summary = (over: Partial<ConfigSummary> = {}): ConfigSummary => ({
  configId: 2, changeKind: 'catalog_addition', state: 'sealed', parentConfigId: 1, contributionSet: 2, priorityModel: 1, selectionRule: 0, configHash: HASH,
  createdAt: '2026-12-28T09:00:00Z', authorRole: 'superadmin', note: 'Published, not activated.', activationCount: 0, lastActivatedAt: null, ...over
});
const version = { version: 2, contentHash: 'b'.repeat(64), parentVersion: 1, basis: 'catalog_addition', publishedAt: '2026-12-28T09:00:00Z', note: '', provenance: null };
const detail = (over: Partial<ConfigDetail> = {}): ConfigDetail => ({
  summary: summary(), relationToActive: 'built on the configuration in force', contributionSet: version, priorityModel: version, selectionRule: version,
  integrity: [{ name: 'manifest', stored: HASH, recomputed: HASH, ok: true }], resolvesInEngine: true, resolutionFailure: null, activations: [], audit: [], limitations: ['Test results are not stored'], ...over
});
const overview = (over: Partial<EngineOverview> = {}): EngineOverview => ({
  activeConfigId: 1, source: 'activation log', activatedAt: null, activatedByRole: null, activatedByUserId: null, activatedByEmail: null, activationReason: null,
  components: [{ component: 'contribution set', activeVersion: 1, latestVersion: 2, versions: 2, lifecycle: 'sealed' }], catalogItems: 155, catalogActive: 153, activeCovered: 152,
  activeNotCovered: ['seated-dumbbell-overhead-tricep-extension'], configCount: 2, sealedNotActivated: 1,
  capabilities: { operationsEnabled: true, twoFactorEnabled: true, blockers: [], canOperate: true }, findings: [], ...over
});
const report = (over: Partial<EngineOperationReport> = {}): EngineOperationReport => ({
  operation: 'validate-catalog-addition', accepted: true, executed: false, findings: [], manifest: null, manifestHash: HASH,
  details: { parentSetHash: 'c'.repeat(64), parentModelHash: 'd'.repeat(64), added: 'x,y', parentConfigId: '1', alreadyPublished: 'False' }, ...over
});
const proposal = (over: Partial<ProposalView> = {}): ProposalView => ({
  additionId: 'd35-two-exercises', declarationHash: 'e'.repeat(64), basis: 'catalog_addition', state: 'draft', configId: null, configState: null,
  entries: [{ id: 'x', isActive: true, priority: 50, liftSpecificity: 'none', contributions: { Triceps: '1' } }], lastOutcome: null, lastOutcomeAt: null, blockers: [], ...over
});

describe('engine logic', () => {
  it('offers activation to a sealed configuration, a return to a historical one and nothing to the active one', () => {
    expect(operationFor('sealed')).toBe('activate');
    expect(operationFor('historical')).toBe('rollback');
    expect(operationFor('active')).toBeNull();
  });

  it('explains every reason an activation is not offered, without deciding anything itself', () => {
    expect(activationBlockers(detail(), overview())).toEqual([]);
    expect(activationBlockers(detail(), null)[0]).toContain('No se ha podido leer');
    const blocked = overview({ capabilities: { operationsEnabled: false, twoFactorEnabled: false, blockers: ['switched off', 'two-factor'], canOperate: false } });
    expect(activationBlockers(detail(), blocked)).toEqual(['switched off', 'two-factor']);
    expect(activationBlockers(detail({ summary: summary({ state: 'active' }) }), overview())).toEqual(['Esta configuración ya es la que está en vigor.']);
    expect(activationBlockers(detail({ integrity: [{ name: 'manifest', stored: 'a', recomputed: 'b', ok: false }] }), overview())[0]).toContain('integridad');
    expect(activationBlockers(detail({ resolvesInEngine: false, resolutionFailure: 'bad' }), overview())[0]).toContain('bad');
    expect(activationBlockers(detail(), overview({ activeConfigId: null }))[0]).toContain('No hay configuración en vigor');
  });

  it('binds a publication to the hashes of an accepted validation only', () => {
    expect(reviewedFrom(null)).toBeNull();
    expect(reviewedFrom(report({ accepted: false }))).toBeNull();
    expect(reviewedFrom(report())).toEqual({ parentSet: 'c'.repeat(64), parentModel: 'd'.repeat(64), manifest: HASH });
    expect(publishBlockers(proposal(), null)[0]).toContain('Valida primero');
    expect(publishBlockers(proposal(), report({ accepted: false }))[0]).toContain('no fue aceptada');
    expect(publishBlockers(proposal(), report())).toEqual([]);
    expect(publishBlockers(proposal({ blockers: ['switched off'] }), report())).toEqual(['switched off']);
    expect(publishBlockers(proposal({ state: 'sealed', blockers: ['already published'] }), null)).toEqual(['already published']);
  });
});

describe('EngineApi', () => {
  afterEach(() => TestBed.resetTestingModule());
  const setup = () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    return { http: TestBed.inject(HttpTestingController), api: TestBed.inject(EngineApi) };
  };

  it('sends activation and publication as separate requests, each with its own proof, and never any role or actor', async () => {
    const { http, api } = setup();
    const proof = { password: 'pw', code: '123456' };
    const publish = api.publishAddition('d35-two-exercises', { parentSet: 's', parentModel: 'm', manifest: 'h' }, proof, true);
    const p = http.expectOne('/api/v1/admin/engine-config/catalog-addition/publish');
    expect(p.request.body).toEqual({ additionId: 'd35-two-exercises', expectedParentSetHash: 's', expectedParentModelHash: 'm', expectedManifestHash: 'h', execute: true, proof });
    p.flush(report());
    await publish;
    const activate = api.activate({ configId: 2, manifestHash: 'h', expectedActiveConfigId: 1, activationId: 'id-1', reason: 'because', reference: '' }, proof, false);
    const a = http.expectOne('/api/v1/admin/engine-config/activate');
    expect(a.request.body).toEqual({ configId: 2, manifestHash: 'h', expectedActiveConfigId: 1, activationId: 'id-1', reason: 'because', reference: '', execute: false, proof });
    expect(Object.keys(a.request.body)).not.toContain('role');
    a.flush(report());
    await activate;
    const rollback = api.rollback({ configId: 1, manifestHash: 'h', expectedActiveConfigId: 2, activationId: 'id-2', reason: 'back', reference: '' }, proof, true);
    const r = http.expectOne('/api/v1/admin/engine-config/rollback');
    expect(r.request.body.toPrevious).toBe(false);
    r.flush(report());
    await rollback;
    http.verify();
  });

  it('sends only the filters that were filled in', async () => {
    const { http, api } = setup();
    const result = api.audit({ operation: 'activate', outcome: '', configId: 2, actor: undefined, page: 1, pageSize: 25 });
    const request = http.expectOne(r => r.url === '/api/v1/admin/engine-config/audit');
    expect(request.request.params.keys().sort()).toEqual(['configId', 'operation', 'page', 'pageSize']);
    request.flush({ total: 0, page: 1, pageSize: 25, items: [] } satisfies AuditPage);
    await result;
    http.verify();
  });
});

function pageSetup(api: Partial<Record<keyof EngineApi, unknown>>, query: Record<string, string> = {}, id = '2') {
  TestBed.configureTestingModule({
    providers: [provideRouter([]), { provide: EngineApi, useValue: api },
      { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id }), queryParamMap: convertToParamMap(query) } } }]
  });
}
/** Lets every pending promise of the page (several chained requests) finish, then renders. */
async function tick(fixture: { whenStable(): Promise<unknown>; detectChanges(): void }) {
  for (let i = 0; i < 3; i++) { await fixture.whenStable(); await new Promise(r => setTimeout(r, 0)); }
  fixture.detectChanges();
}
async function settle<T>(type: new () => T) {
  const fixture = TestBed.createComponent(type);
  fixture.detectChanges();
  await tick(fixture);
  return fixture;
}
const text = (f: { nativeElement: HTMLElement }) => f.nativeElement.textContent ?? '';
const type = (root: HTMLElement, name: string, value: string) => {
  const input = root.querySelector<HTMLInputElement>(`[name=${name}]`)!;
  input.value = value;
  input.dispatchEvent(new Event('input'));
};

describe('EngineConfigDetailPage', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('shows the state, the recomputed checks and what the server cannot tell', async () => {
    pageSetup({ config: vi.fn().mockResolvedValue(detail()), overview: vi.fn().mockResolvedValue(overview()) });
    const f = await settle(EngineConfigDetailPage);
    expect(text(f)).toContain('Sellada y publicada, sin activar');
    expect(text(f)).toContain('Coincide');
    expect(text(f)).toContain('Test results are not stored');
    expect(text(f)).toContain('Nunca se ha activado');
  });

  it('offers no operation, and says why, when the backend would refuse it', async () => {
    const blocked = overview({ capabilities: { operationsEnabled: false, twoFactorEnabled: true, blockers: ['EngineConfig:AuthenticatedOperations is off'], canOperate: false } });
    pageSetup({ config: vi.fn().mockResolvedValue(detail()), overview: vi.fn().mockResolvedValue(blocked) });
    const f = await settle(EngineConfigDetailPage);
    expect(text(f)).toContain('No disponible ahora');
    expect(text(f)).toContain('EngineConfig:AuthenticatedOperations is off');
    expect(f.nativeElement.querySelector('[name=password]')).toBeNull();
  });

  it('offers nothing for the active configuration', async () => {
    pageSetup({ config: vi.fn().mockResolvedValue(detail({ summary: summary({ state: 'active' }) })), overview: vi.fn().mockResolvedValue(overview({ activeConfigId: 2 })) });
    const f = await settle(EngineConfigDetailPage);
    expect(text(f)).toContain('ya es la que está en vigor');
    expect(f.nativeElement.querySelector('[name=password]')).toBeNull();
  });

  it('needs the review, the typed word, the reason, the password and a code before it can send; it sends the reviewed hash and the expected active configuration, then clears the proof', async () => {
    const activate = vi.fn().mockResolvedValue(report({ operation: 'activate', executed: false, accepted: false, findings: ['V-X12 stale'] }));
    pageSetup({ config: vi.fn().mockResolvedValue(detail()), overview: vi.fn().mockResolvedValue(overview()), activate });
    const f = await settle(EngineConfigDetailPage);
    const root: HTMLElement = f.nativeElement;
    const buttons = () => Array.from(root.querySelectorAll<HTMLButtonElement>('.eng-actions button'));
    expect(buttons().every(b => b.disabled)).toBe(true);

    const check = root.querySelector<HTMLInputElement>('[name=reviewed]')!;
    check.checked = true; check.dispatchEvent(new Event('change'));
    type(root, 'reason', 'Cover the catalog addition'); type(root, 'password', 'pw'); type(root, 'code', '123456');
    f.detectChanges();
    expect(buttons().every(b => b.disabled)).toBe(true);          // the word has not been typed
    type(root, 'typed', 'ACTIVAR');
    f.detectChanges();
    expect(buttons().every(b => !b.disabled)).toBe(true);

    buttons()[1].click();
    await tick(f);
    expect(activate).toHaveBeenCalledTimes(1);
    const [request, proof, execute] = activate.mock.calls[0];
    expect(request).toMatchObject({ configId: 2, manifestHash: HASH, expectedActiveConfigId: 1, reason: 'Cover the catalog addition' });
    expect(request.activationId).toMatch(/^panel-/);
    expect(proof).toEqual({ password: 'pw', code: '123456' });
    expect(execute).toBe(true);
    expect(text(f)).toContain('Rechazada por el servidor');   // the server's verdict is what is shown
    expect(text(f)).toContain('V-X12 stale');
    expect(root.querySelector<HTMLInputElement>('[name=password]')!.value).toBe('');
    expect(root.querySelector<HTMLInputElement>('[name=code]')!.value).toBe('');
  });

  it('uses the same request id for a rehearsal and the execution that follows it, and a new one after an execution', async () => {
    const activate = vi.fn().mockResolvedValue(report({ executed: false }));
    pageSetup({ config: vi.fn().mockResolvedValue(detail()), overview: vi.fn().mockResolvedValue(overview()), activate });
    const f = await settle(EngineConfigDetailPage);
    const root: HTMLElement = f.nativeElement;
    const fill = async () => {
      const check = root.querySelector<HTMLInputElement>('[name=reviewed]')!;
      if (!check.checked) { check.checked = true; check.dispatchEvent(new Event('change')); }
      type(root, 'reason', 'Reason long enough'); type(root, 'password', 'pw'); type(root, 'code', '123456'); type(root, 'typed', 'ACTIVAR');
      f.detectChanges();
    };
    const click = async (index: number) => { root.querySelectorAll<HTMLButtonElement>('.eng-actions button')[index].click(); await tick(f); };
    await fill(); await click(0);
    await fill(); await click(1);
    expect(activate.mock.calls[0][0].activationId).toBe(activate.mock.calls[1][0].activationId);
    expect(activate.mock.calls.map(c => c[2])).toEqual([false, true]);
    await fill(); await click(1);
    expect(activate.mock.calls[2][0].activationId).not.toBe(activate.mock.calls[1][0].activationId);
  });
});

describe('EngineProposalsPage', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('does not offer publication until the server has accepted a validation, then binds it to the hashes that validation showed', async () => {
    const publishAddition = vi.fn().mockResolvedValue(report({ operation: 'publish-catalog-addition', executed: true }));
    const api = { proposals: vi.fn().mockResolvedValue([proposal()]), validateAddition: vi.fn().mockResolvedValue(report()), publishAddition };
    pageSetup(api);
    const f = await settle(EngineProposalsPage);
    const root: HTMLElement = f.nativeElement;
    expect(text(f)).toContain('Borrador');
    expect(text(f)).toContain('Valida primero la propuesta');
    expect(root.querySelector('[name=password]')).toBeNull();

    root.querySelector<HTMLButtonElement>('.eng-actions button')!.click();
    await tick(f);
    expect(api.validateAddition).toHaveBeenCalledWith('d35-two-exercises');
    expect(text(f)).toContain('El servidor la acepta');
    const check = root.querySelector<HTMLInputElement>('[name=reviewed]')!;
    check.checked = true; check.dispatchEvent(new Event('change'));
    type(root, 'password', 'pw'); type(root, 'code', '654321'); type(root, 'typed', 'PUBLICAR');
    f.detectChanges();
    const buttons = root.querySelectorAll<HTMLButtonElement>('trazo-engine-operation-panel .eng-actions button');
    buttons[1].click();
    await tick(f);
    expect(publishAddition).toHaveBeenCalledWith('d35-two-exercises', { parentSet: 'c'.repeat(64), parentModel: 'd'.repeat(64), manifest: HASH }, { password: 'pw', code: '654321' }, true);
    expect(text(f)).toContain('Ejecutada');
  });

  it('shows a rejected validation as such and keeps publication blocked', async () => {
    pageSetup({ proposals: vi.fn().mockResolvedValue([proposal()]), validateAddition: vi.fn().mockResolvedValue(report({ accepted: false, findings: ['V-A02 repeated'] })) });
    const f = await settle(EngineProposalsPage);
    f.nativeElement.querySelector('.eng-actions button').click();
    await tick(f);
    expect(text(f)).toContain('El servidor la rechaza');
    expect(text(f)).toContain('V-A02 repeated');
    expect(text(f)).toContain('no fue aceptada');
    expect(f.nativeElement.querySelector('[name=password]')).toBeNull();
  });

  it('shows a sealed proposal without a publication panel', async () => {
    pageSetup({ proposals: vi.fn().mockResolvedValue([proposal({ state: 'sealed', configId: 2, configState: 'sealed' })]) });
    const f = await settle(EngineProposalsPage);
    expect(text(f)).toContain('Sellada y publicada');
    expect(f.nativeElement.querySelector('trazo-engine-operation-panel')).toBeNull();
  });
});

describe('EngineAuditPage', () => {
  afterEach(() => TestBed.resetTestingModule());
  const event = (over = {}) => ({
    eventId: 'ea-1', occurredAt: '2026-12-28T10:00:00Z', operation: 'activate', component: 'configuration', actorUserId: 'u1', actorEmail: 'root@trazo.test', actorRole: 'superadmin',
    proofKind: 'password+totp', configId: 2, previousConfigId: 1, hashes: { manifest: HASH }, outcome: 'executed', rejectionReason: '', reference: 'ref', correlationId: 'trace-1', ...over
  });

  it('lists events, shows a detail with the hashes and never offers to edit or delete', async () => {
    const audit = vi.fn().mockResolvedValue({ total: 1, page: 1, pageSize: 25, items: [event()] });
    pageSetup({ audit }, { configId: '2' });
    const f = await settle(EngineAuditPage);
    expect(audit.mock.calls[0][0]).toMatchObject({ configId: 2, page: 1 });
    expect(text(f)).toContain('Activar');
    expect(text(f)).toContain('root@trazo.test');
    expect(text(f)).not.toMatch(/Eliminar|Borrar|Editar/);
    f.nativeElement.querySelector('tbody button').click();
    f.detectChanges();
    expect(text(f)).toContain('trace-1');
    expect(text(f)).toContain(HASH);
  });

  it('turns the filters into one query, with whole days, and resets them', async () => {
    const audit = vi.fn().mockResolvedValue({ total: 0, page: 1, pageSize: 25, items: [] });
    pageSetup({ audit });
    const f = await settle(EngineAuditPage);
    const root: HTMLElement = f.nativeElement;
    const select = (name: string, value: string) => { const s = root.querySelector<HTMLSelectElement>(`[name=${name}]`)!; s.value = value; s.dispatchEvent(new Event('change')); };
    select('outcome', 'refused'); select('operation', 'activate'); type(root, 'from', '2026-12-01'); type(root, 'to', '2026-12-31'); type(root, 'actor', ' 11111111-1111-1111-1111-111111111111 ');
    f.detectChanges();
    root.querySelector('form')!.dispatchEvent(new Event('submit'));
    await tick(f);
    expect(audit).toHaveBeenLastCalledWith({
      operation: 'activate', component: undefined, outcome: 'refused', configId: undefined, actor: '11111111-1111-1111-1111-111111111111',
      from: '2026-12-01T00:00:00Z', to: '2026-12-31T23:59:59Z', page: 1, pageSize: 25
    });
    expect(text(f)).toContain('No hay eventos con estos filtros');
  });

  it('shows the error of the server', async () => {
    pageSetup({ audit: vi.fn().mockRejectedValue(new Error('boom')) });
    const f = await settle(EngineAuditPage);
    expect(f.nativeElement.querySelector('[role=alert]')).not.toBeNull();
  });
});

describe('EngineOverviewPage and EngineComparePage', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('says which active exercises the configuration in force does not know', async () => {
    pageSetup({ overview: vi.fn().mockResolvedValue(overview()), configs: vi.fn().mockResolvedValue([summary({ configId: 1, state: 'active', changeKind: 'legacy', parentConfigId: null })]) });
    const f = await settle(EngineOverviewPage);
    expect(text(f)).toContain('152 de 153');
    expect(text(f)).toContain('seated-dumbbell-overhead-tricep-extension');
    expect(text(f)).toContain('Configuración original');
    expect(text(f)).toContain('no conoce 1 ejercicio');
  });

  it('shows what was added, what did not change and the limits of what is measured', async () => {
    const part = (component: string) => ({ component, fromVersion: 1, toVersion: 2, fromHash: 'f'.repeat(64), toHash: 'g'.repeat(64), identical: false, added: ['x', 'y'], removed: [], changed: [], unchangedCount: 153, truncated: false });
    const compare = vi.fn().mockResolvedValue({
      from: summary({ configId: 1, state: 'active', changeKind: 'legacy' }), to: summary(), contributionSet: part('contribution set'), priorityModel: part('priority model'), liftSpecificity: part('lift specificity'),
      objectiveSectionChanged: false, selectionRuleChanged: false, ruleParameterChanges: [], invariants: ['no existing priority changed'], limitations: ['synthetic grid']
    });
    pageSetup({ configs: vi.fn().mockResolvedValue([summary({ configId: 1, state: 'active' }), summary()]), compare }, { from: '1', to: '2' });
    const f = await settle(EngineComparePage);
    expect(compare).toHaveBeenCalledWith(1, 2);
    expect(text(f)).toContain('no existing priority changed');
    expect(text(f)).toContain('Añadidos: x, y');
    expect(text(f)).toContain('153');
    expect(text(f)).toContain('synthetic grid');
    expect(text(f)).toContain('impacto sobre planes');
  });
});
