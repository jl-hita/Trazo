import { Component, ViewEncapsulation, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { UiButtonComponent } from '../../shared/ui/ui-button.component';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/api-error';
import { UI_COPY } from '../../core/ui-copy';
import { CommunityAdminApi, GlobalChallenge, GlobalChallengeForm, ChallengeMetric } from './community.api';
import { BADGE_COLORS, BADGE_ICONS } from './badge-catalog';

interface Draft extends Omit<GlobalChallengeForm, 'targets'> {
  target1: number | null;
  target2: number | null;
  target3: number | null;
}

const emptyDraft = (): Draft => ({
  titleEs: '', titleEn: '', textEs: '', textEn: '', icon: 'flame', color: 'orange', metric: 'training_days', minPerWeek: 2,
  startsOn: '', endsOn: '', target1: null, target2: null, target3: null
});

/** The challenges for everyone: the list (administrators) and the form to publish them (superadmin). */
@Component({
  selector: 'trazo-global-challenges',
  standalone: true,
  imports: [FormsModule, UiButtonComponent],
  encapsulation: ViewEncapsulation.None,
  templateUrl: './global-challenges.component.html'
})
export class GlobalChallengesComponent {
  private readonly api = inject(CommunityAdminApi);
  protected readonly auth = inject(AuthService);
  protected readonly labels = UI_COPY.globalChallenges;
  protected readonly icons = Object.keys(BADGE_ICONS);
  protected readonly colors = Object.keys(BADGE_COLORS);
  protected readonly paths = BADGE_ICONS;
  protected readonly palette = BADGE_COLORS;
  protected readonly metrics: ChallengeMetric[] = ['training_days', 'active_weeks', 'cardio_days', 'cardio_minutes', 'cardio_km'];

  protected readonly items = signal<GlobalChallenge[]>([]);
  protected readonly draft = signal<Draft | null>(null);
  protected readonly editing = signal<string | null>(null);
  protected readonly locked = signal(false);
  protected readonly saving = signal(false);
  protected readonly deleting = signal<string | null>(null);
  protected readonly error = signal('');

  constructor() { void this.load(); }

  private async load(): Promise<void> {
    try {
      this.items.set(await this.api.challenges());
    } catch (e) { this.error.set(errorMessage(e)); }
  }

  protected create(): void {
    this.editing.set(null);
    this.locked.set(false);
    this.draft.set(emptyDraft());
    this.error.set('');
  }

  protected edit(item: GlobalChallenge): void {
    const [target1 = null, target2 = null, target3 = null] = item.targets;
    this.editing.set(item.id);
    this.locked.set(item.participants > 0);
    this.draft.set({ ...item, target1, target2, target3 });
    this.error.set('');
  }

  protected change(patch: Partial<Draft>): void {
    this.draft.update(d => (d ? { ...d, ...patch } : d));
  }

  protected async save(): Promise<void> {
    const d = this.draft();
    if (!d) return;
    const form: GlobalChallengeForm = {
      titleEs: d.titleEs, titleEn: d.titleEn, textEs: d.textEs, textEn: d.textEn, icon: d.icon, color: d.color, metric: d.metric,
      minPerWeek: d.minPerWeek, startsOn: d.startsOn, endsOn: d.endsOn,
      targets: [d.target1, d.target2, d.target3].filter((t): t is number => typeof t === 'number')
    };
    this.saving.set(true);
    try {
      await this.api.saveChallenge(this.editing(), form);
      this.draft.set(null);
      this.error.set('');
      await this.load();
    } catch (e) { this.error.set(errorMessage(e)); }
    finally { this.saving.set(false); }
  }

  protected async remove(id: string): Promise<void> {
    try {
      await this.api.deleteChallenge(id);
      this.deleting.set(null);
      await this.load();
    } catch (e) { this.error.set(errorMessage(e)); }
  }
}
