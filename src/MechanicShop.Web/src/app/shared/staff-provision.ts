import { Component, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { AuthStore } from '../core/auth-store';
import { problemMessage } from '../core/api';
@Component({
  selector: 'app-staff-provision',
  imports: [FormsModule],
  template: ` @if (auth.isManager()) {
    <section class="card" style="margin-bottom:24px">
      <h2>Create technician login</h2>
      <p class="muted">
        Only managers can create technician accounts. Link an existing technician or create a new
        roster entry.
      </p>
      <form (ngSubmit)="save()">
        <label class="field"
          >Technician<select class="select" name="employee" [(ngModel)]="employeeId">
            <option value="">New technician</option>
            @for (person of unlinked(); track person.employeeId) {
              <option [value]="person.employeeId">{{ person.fullName }}</option>
            }
          </select></label
        >
        <label class="field"
          >Full name<input
            class="input"
            name="name"
            [(ngModel)]="fullName"
            required
            minlength="2"
            maxlength="100"
        /></label>
        <label class="field"
          >Email<input
            class="input"
            name="email"
            type="email"
            [(ngModel)]="email"
            required
            autocomplete="off"
        /></label>
        <label class="field"
          >Initial password<input
            class="input"
            name="password"
            type="password"
            [(ngModel)]="password"
            required
            minlength="8"
            autocomplete="new-password"
        /></label>
        @if (message()) {
          <p role="status">{{ message() }}</p>
        }
        <button class="btn btn--brand" [disabled]="busy()">
          {{ busy() ? 'Creating…' : 'Create technician account' }}
        </button>
      </form>
      <h3>Manage technicians</h3>
      @for (person of roster(); track person.employeeId) {
        <div style="display:flex;gap:8px;margin:12px 0">
          <input
            class="input"
            [(ngModel)]="names[person.employeeId]"
            [attr.aria-label]="'Name of ' + person.fullName"
          /><button class="btn" [disabled]="busy()" (click)="rename(person.employeeId)">
            Save name</button
          ><span>{{ person.userId ? 'Login enabled' : 'No login' }}</span>
        </div>
      }
    </section>
  }`,
})
export class StaffProvision {
  protected auth = inject(AuthStore);
  private http = inject(HttpClient);
  protected roster = signal<
    { employeeId: string; fullName: string; role: number; userId: string | null }[]
  >([]);
  protected names: Record<string, string> = {};
  protected unlinked() {
    return this.roster().filter((x) => !x.userId);
  }
  protected employeeId = '';
  protected fullName = '';
  protected email = '';
  protected password = '';
  protected busy = signal(false);
  protected message = signal('');
  ngOnInit() {
    if (this.auth.isManager()) this.load();
  }
  private load() {
    this.http
      .get<{ employeeId: string; fullName: string; role: number; userId: string | null }[]>(
        '/api/employees',
      )
      .subscribe({
        next: (r) => {
          this.roster.set(r.filter((x) => x.role === 0));
          for (const person of r) this.names[person.employeeId] = person.fullName;
        },
        error: (e: HttpErrorResponse) =>
          this.message.set(problemMessage(e) ?? 'Could not load technicians'),
      });
  }
  protected rename(id: string) {
    this.busy.set(true);
    this.http.put('/api/users/technicians/' + id, { fullName: this.names[id] }).subscribe({
      next: () => {
        this.busy.set(false);
        this.message.set('Technician updated.');
        this.load();
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.message.set(problemMessage(e) ?? 'Update failed');
      },
    });
  }
  protected save() {
    if (this.busy()) return;
    this.busy.set(true);
    this.message.set('');
    this.http
      .post('/api/users/staff', {
        fullName: this.fullName,
        email: this.email,
        password: this.password,
        role: 'Technician',
        employeeId: this.employeeId || null,
      })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.password = '';
          this.email = '';
          this.fullName = '';
          this.employeeId = '';
          this.message.set('Technician account created.');
          this.load();
        },
        error: (e: HttpErrorResponse) => {
          this.busy.set(false);
          this.message.set(problemMessage(e) ?? 'Creation failed');
        },
      });
  }
}
