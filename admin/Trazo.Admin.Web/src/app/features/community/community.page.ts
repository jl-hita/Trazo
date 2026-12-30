import { Component, ViewEncapsulation, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { UiButtonComponent } from '../../shared/ui/ui-button.component';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/api-error';
import { UI_COPY } from '../../core/ui-copy';
import { GlobalChallengesComponent } from './global-challenges.component';
import { CommunityAdminApi, CommunityAdminSettings, CommunityReportItem, CommunityResolution } from './community.api';

/** Moderation of the private groups (administrators), and the switch and limits of Community (superadmin). */
@Component({
  selector: 'trazo-community-page',
  standalone: true,
  imports: [FormsModule, DatePipe, UiButtonComponent, GlobalChallengesComponent],
  encapsulation: ViewEncapsulation.None,
  styleUrl: './community.page.scss',
  templateUrl: './community.page.html'
})
export class CommunityPageComponent {
  private readonly api = inject(CommunityAdminApi);
  protected readonly auth = inject(AuthService);
  protected readonly labels = UI_COPY.community;

  protected readonly settings = signal<CommunityAdminSettings | null>(null);
  protected readonly reports = signal<CommunityReportItem[]>([]);
  protected readonly resolved = signal(false);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal('');
  /** The destructive action awaiting a second click. */
  protected readonly pending = signal<{ id: string; action: CommunityResolution } | null>(null);

  constructor() { void this.load(); }

  protected async load(): Promise<void> {
    this.loading.set(true);
    try {
      const [settings, reports] = await Promise.all([this.api.settings(), this.api.reports(this.resolved())]);
      this.settings.set(settings);
      this.reports.set(reports);
      this.error.set('');
    } catch (e) { this.error.set(errorMessage(e)); }
    finally { this.loading.set(false); }
  }

  protected showResolved(value: boolean): void {
    this.resolved.set(value);
    this.reports.set([]);
    void this.load();
  }

  protected change(patch: Partial<CommunityAdminSettings>): void {
    this.settings.update(s => (s ? { ...s, ...patch } : s));
    this.saved.set(false);
  }

  protected async save(): Promise<void> {
    const settings = this.settings();
    if (!settings) return;
    this.saving.set(true);
    try {
      await this.api.saveSettings(settings);
      this.saved.set(true);
      this.error.set('');
    } catch (e) { this.error.set(errorMessage(e)); }
    finally { this.saving.set(false); }
  }

  protected async resolve(id: string, action: CommunityResolution): Promise<void> {
    try {
      await this.api.resolve(id, action);
      this.pending.set(null);
      await this.load();
    } catch (e) { this.error.set(errorMessage(e)); }
  }
}
