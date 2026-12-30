import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { UI_COPY } from '../../core/ui-copy';
import { SecurityPageComponent } from './security.page';

describe('SecurityPageComponent', () => {
  const details = { secret: 'JBSWY3DPEHPK3PXP', provisioningUri: 'otpauth://totp/TRAZO%3Aa%40b.test?secret=JBSWY3DPEHPK3PXP&issuer=TRAZO' };

  function create(auth: Partial<AuthService>) {
    TestBed.configureTestingModule({
      imports: [SecurityPageComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: { user: () => null, home: '/', ...auth } }]
    });
    const fixture = TestBed.createComponent(SecurityPageComponent);
    fixture.detectChanges();
    return fixture;
  }

  async function submit(fixture: ReturnType<typeof create>, id: string, value: string): Promise<void> {
    const input = fixture.nativeElement.querySelector(`#${id}`) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const alert = (fixture: ReturnType<typeof create>) => fixture.nativeElement.querySelector('[role="alert"]')?.textContent?.trim();

  it('shows a QR code and the key once the password is accepted', async () => {
    const fixture = create({ setupTwoFactor: () => Promise.resolve(details) });
    await submit(fixture, 'tfa-password', 'secret');
    expect(fixture.nativeElement.querySelector('img').getAttribute('src')).toMatch(/^data:image\/gif;base64,/);
    expect(fixture.nativeElement.textContent).toContain(details.secret);
  });

  it('says that the password is wrong', async () => {
    const fixture = create({ setupTwoFactor: () => Promise.reject({ status: 400 }) });
    await submit(fixture, 'tfa-password', 'wrong');
    expect(alert(fixture)).toBe(UI_COPY.security.wrongPassword);
  });

  it('says that the code is wrong', async () => {
    const fixture = create({ setupTwoFactor: () => Promise.resolve(details), enableTwoFactor: () => Promise.reject({ status: 400 }) });
    await submit(fixture, 'tfa-password', 'secret');
    await submit(fixture, 'tfa-code', '000000');
    expect(alert(fixture)).toBe(UI_COPY.security.wrongCode);
  });
});
