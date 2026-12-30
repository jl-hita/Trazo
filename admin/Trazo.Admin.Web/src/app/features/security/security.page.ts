import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/api-error';
import { UI_COPY } from '../../core/ui-copy';
import { UiButtonComponent } from '../../shared/ui/ui-button.component';
import { UiFormFieldComponent } from '../../shared/ui/ui-form-field.component';

/** Turning on two-factor authentication, which the administration roles need. */
@Component({
  selector: 'trazo-security-page',
  standalone: true,
  imports: [FormsModule, UiButtonComponent, UiFormFieldComponent],
  templateUrl: './security.page.html'
})
export class SecurityPageComponent {
  protected readonly copy = UI_COPY.security;
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly password = signal('');
  protected readonly code = signal('');
  protected readonly setup = signal<{ secret: string; provisioningUri: string } | null>(null);
  protected readonly recovery = signal<string[]>([]);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected async start(): Promise<void> {
    await this.run(async () => {
      this.setup.set(await this.auth.setupTwoFactor(this.password()));
      this.password.set('');
    });
  }

  protected async enable(): Promise<void> {
    await this.run(async () => {
      this.recovery.set(await this.auth.enableTwoFactor(this.code().trim()));
      this.setup.set(null);
      this.code.set('');
    });
  }

  protected done(): Promise<boolean> {
    return this.router.navigateByUrl(this.auth.home);
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set('');
    try { await action(); } catch (e) { this.error.set(errorMessage(e)); } finally { this.busy.set(false); }
  }
}
