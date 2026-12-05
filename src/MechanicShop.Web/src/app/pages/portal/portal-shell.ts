import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';

import { CustomerProfileMenu } from '../../shared/customer-profile-menu';

import { AuthStore } from '../../core/auth-store';
import { NotificationBadgeService } from '../../core/notifications';

@Component({
  selector: 'app-portal-shell',
  imports: [RouterLink, RouterOutlet, CustomerProfileMenu],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './portal-shell.html',
  styleUrl: './portal-shell.scss',
})
export class PortalShellPage {
  private readonly router = inject(Router);

  protected readonly auth = inject(AuthStore);
  protected readonly badge = inject(NotificationBadgeService);
  private notificationTimer?: ReturnType<typeof setInterval>;
  ngOnDestroy(): void { if(this.notificationTimer)clearInterval(this.notificationTimer); }
  ngOnInit(): void {
    this.notificationTimer=setInterval(()=>this.badge.refresh('portal'),15000);
    this.badge.refresh('portal');
  }

  protected logout(): void {
    this.auth.logout();
    void this.router.navigate(['/login']);
  }
}
