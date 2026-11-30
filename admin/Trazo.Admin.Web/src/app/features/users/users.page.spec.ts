import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from '../../core/auth.service';
import { UsersApi } from './users.api';
import { UsersPageComponent } from './users.page';

const emptyPage = { items: [], page: 1, pageSize: 25, totalCount: 0, totalPages: 1 };

async function createPage(listUsers: ReturnType<typeof vi.fn>, overrides: Record<string, unknown> = {}) {
  const api = {
    listUsers,
    listPremiumGrants: vi.fn().mockResolvedValue([]),
    ...overrides
  };
  await TestBed.configureTestingModule({
    imports: [UsersPageComponent],
    providers: [
      { provide: UsersApi, useValue: api },
      { provide: AuthService, useValue: { user: () => ({ id: 'admin' }) } }
    ]
  }).compileComponents();
  const fixture = TestBed.createComponent(UsersPageComponent);
  fixture.detectChanges();
  return { fixture, api };
}

describe('UsersPageComponent', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('shows loading and then the empty state', async () => {
    let resolveList!: (value: typeof emptyPage) => void;
    const listUsers = vi.fn(() => new Promise<typeof emptyPage>(resolve => { resolveList = resolve; }));
    const { fixture } = await createPage(listUsers);

    expect(fixture.nativeElement.textContent).toContain('Cargando…');
    resolveList(emptyPage);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('No hay usuarios que coincidan con estos filtros.');
  });

  it('renders API errors in an accessible alert', async () => {
    const listUsers = vi.fn().mockRejectedValue(new HttpErrorResponse({ status: 500, error: { error: 'API no disponible' } }));
    const { fixture } = await createPage(listUsers);
    await fixture.whenStable();
    fixture.detectChanges();

    const alert = fixture.nativeElement.querySelector('.users-error') as HTMLElement;
    expect(alert).not.toBeNull();
    expect(alert.getAttribute('role')).toBe('alert');
    expect(alert.textContent?.trim().length).toBeGreaterThan(0);
  });

  it('opens the create-user form from the list action', async () => {
    const listUsers = vi.fn().mockResolvedValue(emptyPage);
    const { fixture } = await createPage(listUsers);
    await fixture.whenStable();
    fixture.detectChanges();

    const createButton = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
      .find(button => button.textContent?.includes('Crear usuario'));
    expect(createButton).toBeDefined();
    createButton!.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Enviaremos un enlace seguro');
    expect(fixture.nativeElement.querySelector('#new-user-email')).not.toBeNull();
  });
  it('requires an explicit email confirmation before clearing training data', async () => {
    const summary = {
      id: 'target', email: 'target@example.com', displayName: 'Target', role: 'user',
      emailVerified: true, twoFactorEnabled: false, hasPassword: true, hasGoogle: false,
      disabled: false, lockedOut: false, createdAt: '2026-01-01T00:00:00Z', lastLoginAt: null
    };
    const detail = { ...summary, failedLoginAttempts: 0, disabledAt: null, activeSessionCount: 0, sessions: [] };
    const listUsers = vi.fn().mockResolvedValue({ ...emptyPage, items: [summary], totalCount: 1 });
    const clearTrainingData = vi.fn().mockResolvedValue({ trainingDataCleared: true, rowsDeleted: 4 });
    const { fixture } = await createPage(listUsers, {
      getUser: vi.fn().mockResolvedValue(detail),
      clearTrainingData
    });
    await fixture.whenStable();
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('.users-table tr.row') as HTMLElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    const requestButton = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
      .find(button => button.textContent?.includes('Borrar datos de entrenamiento'));
    expect(requestButton).toBeDefined();
    requestButton!.click();
    fixture.detectChanges();

    const confirmInput = fixture.nativeElement.querySelector('#clear-training-data-email') as HTMLInputElement;
    expect(confirmInput).not.toBeNull();
    const confirmButton = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
      .find(button => button.textContent?.includes('Confirmar borrado de entrenamiento'));
    expect(confirmButton).toBeDefined();
    expect(confirmButton!.disabled).toBe(true);
    expect(clearTrainingData).not.toHaveBeenCalled();

    confirmInput.value = 'target@example.com';
    confirmInput.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(confirmButton!.disabled).toBe(false);
    confirmButton!.click();
    await fixture.whenStable();
    expect(clearTrainingData).toHaveBeenCalledWith('target', 'target@example.com');
  });

});
