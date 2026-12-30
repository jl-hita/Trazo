import { Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { Router } from '@angular/router';
import { catchError, firstValueFrom, from, switchMap, throwError } from 'rxjs';

export interface UserSummary { id: string; email: string; displayName: string; role: string; twoFactorEnabled: boolean; googleLinked?: boolean; }
interface TokenResponse { accessToken: string; refreshToken: string; user: UserSummary; }
export type LoginResult = { status: 'ok' } | { status: 'two-factor'; challengeToken: string };

const KEY = 'trazo.admin.session';

/**
 * Admin session. Tokens live in sessionStorage (cleared when the tab closes).
 * Access is role-specific: superadmins see everything, while commercial and accountant roles see their assigned panels.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private session: TokenResponse | null = this.load();
  readonly user = signal<UserSummary | null>(this.session?.user ?? null);

  get accessToken(): string | null { return this.session?.accessToken ?? null; }
  get isSuperadmin(): boolean { return this.user()?.role === 'superadmin'; }
  /** Administrators and superadmins may use the console; administrators only see the plan reviews. */
  get isStaff(): boolean { return this.user()?.role === 'admin' || this.isSuperadmin; }
  /** The accountant (gestor) only sees the tax management. */
  get isAccountant(): boolean { return this.user()?.role === 'accountant'; }
  /** The commercial role manages marketing and the referral programme. */
  get isCommercial(): boolean { return this.user()?.role === 'commercial'; }
  get canUseConsole(): boolean { return this.isStaff || this.isAccountant || this.isCommercial; }
  get canSeeMarketing(): boolean { return this.isSuperadmin || this.isCommercial; }
  get canSeeReferrals(): boolean { return this.isSuperadmin || this.isCommercial; }
  get canSeeFiscal(): boolean { return this.isSuperadmin || this.isAccountant; }
  /** Landing page of each role. */
  get home(): string { return this.isSuperadmin ? '/overview' : this.isAccountant ? '/fiscal' : this.isCommercial ? '/marketing' : '/reviews'; }
  get hasSession(): boolean { return this.session !== null; }
  private refreshing: Promise<string> | null = null;

  async login(email: string, password: string): Promise<LoginResult> {
    const r = await firstValueFrom(this.http.post<TokenResponse & { twoFactorRequired?: boolean; challengeToken?: string }>(
      '/api/v1/auth/login', { email, password, deviceName: 'Admin web' }));
    if (r.twoFactorRequired && r.challengeToken) return { status: 'two-factor', challengeToken: r.challengeToken };
    this.store(r);
    return { status: 'ok' };
  }

  async verifyTwoFactor(challengeToken: string, code: string): Promise<void> {
    this.store(await firstValueFrom(this.http.post<TokenResponse>(
      '/api/v1/auth/2fa/verify', { challengeToken, code, deviceName: 'Admin web' })));
  }

  /**
   * True when the stored session can be used: the access token is still valid, or a refresh succeeds.
   * Called by the route guard so an expired session goes straight to the login page.
   */
  async ensureFreshSession(): Promise<boolean> {
    if (!this.session) return false;
    if (!this.accessTokenExpired()) return true;
    try { await this.refresh(); return true; } catch { return false; }
  }

  private accessTokenExpired(): boolean {
    try {
      const payload = this.session!.accessToken.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
      const exp = JSON.parse(atob(payload)).exp as number;
      return exp * 1000 - 30_000 <= Date.now();
    } catch { return true; }
  }

  /** Exchanges the refresh token for a new pair. Concurrent callers share one request, because refresh tokens rotate. */
  refresh(): Promise<string> {
    const current = this.session;
    if (!current) return Promise.reject(new Error('No session.'));
    this.refreshing ??= firstValueFrom(this.http.post<TokenResponse>(
      '/api/v1/auth/refresh', { refreshToken: current.refreshToken, deviceName: 'Admin web' }))
      .then(r => { this.store(r); return r.accessToken; })
      .finally(() => { this.refreshing = null; });
    return this.refreshing;
  }

  /** Starts two-factor setup; the server asks for the password again. */
  setupTwoFactor(password: string): Promise<{ secret: string; provisioningUri: string }> {
    return firstValueFrom(this.http.post<{ secret: string; provisioningUri: string }>('/api/v1/auth/2fa/setup', { password }));
  }

  async enableTwoFactor(code: string): Promise<string[]> {
    const result = await firstValueFrom(this.http.post<{ recoveryCodes: string[] }>('/api/v1/auth/2fa/enable', { code }));
    if (this.session) this.store({ ...this.session, user: { ...this.session.user, twoFactorEnabled: true } });
    return result.recoveryCodes;
  }

  async logout(): Promise<void> {
    const hadSession = this.session !== null;
    try {
      if (hadSession) await firstValueFrom(this.http.post('/api/v1/auth/logout', { refreshToken: this.session?.refreshToken }));
    } catch { /* token already invalid */ }
    this.clear();
  }

  clear(): void {
    this.session = null;
    this.user.set(null);
    try { sessionStorage.removeItem(KEY); } catch { /* storage unavailable */ }
  }

  private store(r: TokenResponse): void {
    this.session = r;
    this.user.set(r.user);
    try { sessionStorage.setItem(KEY, JSON.stringify(r)); } catch { /* storage unavailable */ }
  }

  private load(): TokenResponse | null {
    try { return JSON.parse(sessionStorage.getItem(KEY) ?? 'null'); } catch { return null; }
  }
}

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const isApi = req.url.startsWith('/api/');
  const isAuthCall = ['/api/v1/auth/login', '/api/v1/auth/refresh', '/api/v1/auth/2fa/verify'].some(u => req.url.startsWith(u));
  const withToken = (r: HttpRequest<unknown>, token: string | null) =>
    token && isApi && !isAuthCall ? r.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : r;

  return next(withToken(req, auth.accessToken)).pipe(
    catchError((error: unknown) => {
      // Access tokens last 15 minutes: on a 401 renew the session once and retry the request.
      // Staff without two-factor are refused by every administration route: take them to where it is turned on.
      if (error instanceof HttpErrorResponse && error.status === 403 && isApi && auth.user() && !auth.user()!.twoFactorEnabled) {
        void router.navigateByUrl('/security');
      }
      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || !isApi || isAuthCall || !auth.hasSession) {
        return throwError(() => error);
      }
      return from(auth.refresh().catch(() => null)).pipe(
        switchMap(token => {
          if (token) return next(withToken(req, token));
          auth.clear();
          void router.navigateByUrl('/login');
          return throwError(() => error);
        }));
    }));
};
