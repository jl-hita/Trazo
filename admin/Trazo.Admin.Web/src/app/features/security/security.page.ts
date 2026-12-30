import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import qrcode from 'qrcode-generator';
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
  protected readonly setup = signal<{ secret: string; provisioningUri: string; qr: string } | null>(null);
  protected readonly recovery = signal<string[]>([]);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected async start(): Promise<void> {
    await this.run(async () => {
      const details = await this.auth.setupTwoFactor(this.password());
      this.setup.set({ ...details, qr: qrImage(details.provisioningUri) });
      this.password.set('');
    }, this.copy.wrongPassword);
  }

  protected async enable(): Promise<void> {
    await this.run(async () => {
      this.recovery.set(await this.auth.enableTwoFactor(this.code().trim()));
      this.setup.set(null);
      this.code.set('');
    }, this.copy.wrongCode);
  }

  protected done(): Promise<boolean> {
    return this.router.navigateByUrl(this.auth.home);
  }

  /** A rejected request (400) means something different at each step, so each one says what to check. */
  private async run(action: () => Promise<void>, rejected: string): Promise<void> {
    this.busy.set(true);
    this.error.set('');
    try {
      await action();
    } catch (e) {
      const status = (e as { status?: unknown } | null)?.status;
      this.error.set(status === 400 ? rejected : status === 409 ? this.copy.alreadyEnabled : errorMessage(e));
    } finally {
      this.busy.set(false);
    }
  }
}

/** Drawn in the browser: the secret is never sent anywhere to build the image. */
function qrImage(text: string): string {
  const qr = qrcode(0, 'M');
  qr.addData(text);
  qr.make();
  return qr.createDataURL(5, 20);
}
