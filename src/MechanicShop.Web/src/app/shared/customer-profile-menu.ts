import { ChangeDetectionStrategy, Component, ElementRef, HostListener, inject, signal, viewChild } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthStore } from '../core/auth-store';
import { NotificationBadgeService } from '../core/notifications';

@Component({
  selector: 'app-customer-profile-menu',
  imports: [RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button #trigger type="button" class="btn btn--outline profileTrigger"
      [attr.aria-expanded]="open()" (click)="open.set(!open())">
      <span aria-hidden="true">◉</span> My Profile
      @if (badge.unread() > 0) { <span class="count">{{ badge.unread() }}</span> }
      <span aria-hidden="true">⌄</span>
    </button>
    @if (open()) {
      <nav class="profileDropdown" aria-label="My Profile">
        <div class="profileIdentity"><b>{{ auth.fullName() }}</b><small>Your account & records</small></div>
        @for (item of links; track item.path) {
          <a [routerLink]="item.path" routerLinkActive="active"
            [routerLinkActiveOptions]="{ exact: true }" ariaCurrentWhenActive="page"
            (click)="open.set(false)">{{ item.label }}
            @if (item.path === '/portal/notifications' && badge.unread() > 0) {
              <span class="count">{{ badge.unread() }}</span>
            }
          </a>
        }
      </nav>
    }
  `,
  styles: `
    :host { position: relative; display: inline-block; }
    .profileTrigger { gap: .5rem; white-space: nowrap; }
    .profileDropdown { position: absolute; top: calc(100% + .6rem); right: 0; z-index: 1100;
      width: min(280px, calc(100vw - 32px)); max-height: calc(100dvh - 100px); overflow-y: auto;
      padding: .65rem; background: var(--surface, #fff); border: 1px solid var(--line);
      border-radius: 16px; box-shadow: 0 18px 50px #0f172a26; }
    .profileIdentity { display: grid; gap: .2rem; padding: .65rem .8rem .85rem; border-bottom: 1px solid var(--line); margin-bottom: .35rem; }
    small { color: var(--ink-2); }
    a { display: flex; align-items: center; justify-content: space-between; padding: .65rem .8rem;
      color: var(--ink); text-decoration: none; border-radius: 9px; font-size: .9rem; }
    a:hover, a.active { background: var(--brand-soft); color: var(--brand-2); }
    a:focus-visible, button:focus-visible { outline: 2px solid var(--brand-2); outline-offset: 2px; }
    .count { background: var(--brand-soft); color: var(--brand-2); padding: .1rem .4rem; border-radius: 20px; font-size: .75rem; }
  `,
})
export class CustomerProfileMenu {
  protected readonly auth = inject(AuthStore);
  protected readonly badge = inject(NotificationBadgeService);
  private readonly element = inject(ElementRef<HTMLElement>);
  private readonly trigger = viewChild<ElementRef<HTMLButtonElement>>('trigger');
  protected readonly open = signal(false);
  protected readonly links = [
    { path: '/portal/profile', label: 'Profile details' },
    { path: '/portal', label: 'Dashboard' },
    { path: '/portal/vehicles', label: 'My Vehicles' },
    { path: '/portal/repairs', label: 'My Repairs' },
    { path: '/portal/invoices', label: 'Invoices' },
    { path: '/portal/appointments', label: 'Appointments' },
    { path: '/portal/notifications', label: 'Notifications' },
  ];
  @HostListener('document:click', ['$event'])
  onOutsideClick(event: MouseEvent): void {
    if (!this.element.nativeElement.contains(event.target as Node)) this.open.set(false);
  }
  @HostListener('keydown.escape')
  onEscape(): void { this.open.set(false); this.trigger()?.nativeElement.focus(); }
  @HostListener('focusout', ['$event'])
  onFocusOut(event: FocusEvent): void {
    if (!this.element.nativeElement.contains(event.relatedTarget as Node)) this.open.set(false);
  }
}
