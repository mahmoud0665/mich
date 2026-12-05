import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';

import { AuthStore } from '../../core/auth-store';
import { environment } from '../../../environments/environment';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class LoginPage {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly auth = inject(AuthStore);

  protected readonly email = signal('');
  protected readonly password = signal('');
  protected readonly showPassword = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly returnUrl: string | null =
    this.route.snapshot.queryParamMap.get('returnUrl');

  protected togglePassword(): void {
    this.showPassword.update(s => !s);
  }

  /** Start the backend Google OAuth flow. The backend redirects the browser to
   * Google, and Google sends it back to `/auth/callback#access_token=...` which
   * exchanges the token and lands the user on their destination. */
  protected googleLogin(): void {
    const host = window.location.hostname;
    const loopback = host === 'localhost' || host === '127.0.0.1' || host === '[::1]';
    if (!loopback && (window.location.protocol !== 'https:' || /^\d+\.\d+\.\d+\.\d+$/.test(host) || host.includes(':'))) {
      this.error.set('Google sign-in requires an HTTPS website address on other devices. It cannot use a local network IP address. Use email and password here, or open the configured HTTPS website.');
      return;
    }
    const returnUrl = this.returnUrl ?? '/portal';
    window.location.href = `${environment.apiUrl}/api/auth/google?returnUrl=${encodeURIComponent(returnUrl)}`;
  }

  protected async submit(): Promise<void> {
    this.error.set(null);

    const email = this.email().trim();
    const password = this.password().trim();

    if (!email || !password) {
      this.error.set('Please enter both email and password.');
      return;
    }

    try {
      await this.auth.login(email, password);

      // Each role gets its own home; a returnUrl from a guard bounce still wins.
      const home = this.auth.isManager()
        ? '/dashboard'
        : this.auth.hasStaffRole() ? '/tech-home' : '/portal';

      await this.router.navigateByUrl(this.returnUrl ?? home);
    } catch (ex) {
      this.error.set(
        ex instanceof HttpErrorResponse && typeof ex.error?.detail === 'string'
          ? ex.error.detail
          : 'Unable to sign in. Check your email and password.');
    }
  }
}
