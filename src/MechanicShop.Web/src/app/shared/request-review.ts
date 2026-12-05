import { Component, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { AppointmentRequestRow, ServiceOption } from '../core/types';
import { fmtMinute } from '../core/format';
import { problemMessage } from '../core/api';
@Component({
  selector: 'app-request-review',
  imports: [FormsModule],
  template: ` <section class="card" style="margin-bottom:24px">
    <div class="card__header">
      <h2>Appointment requests</h2>
      <button class="btn" (click)="load()">Refresh</button>
    </div>
    @if (error()) {
      <p class="al al--err">{{ error() }}</p>
    }
    @if (loading()) {
      <p>Loading requests…</p>
    }
    <div style="max-height:520px;overflow:auto">
    @for (row of rows(); track row.appointmentRequestId) {
      <article style="padding:16px;border-bottom:1px solid #ddd">
        <b>{{ row.customerName }} · {{ row.licensePlate }}</b>
        <p>
          {{ row.preferredDate }}
          {{ row.startsAtMinute !== null ? time(row.startsAtMinute) : 'Legacy request: approval selects the first available time' }} ·
          {{ row.serviceTaskName ?? 'Inspection' }}
        </p>
        <p class="muted">{{ row.notes }}</p>
        @if (row.serviceTaskId === null) {
          <select class="select" [(ngModel)]="service[row.appointmentRequestId]">
            <option value="">Choose inspection service</option>
            @for (item of services(); track item.serviceTaskId) {
              <option [value]="item.serviceTaskId">{{ item.name }}</option>
            }
          </select>
        }
        <input
          class="input"
          placeholder="Note to customer (optional)"
          maxlength="500"
          [(ngModel)]="notes[row.appointmentRequestId]"
        />
        <button
          class="btn btn--brand"
          [disabled]="busy() || (row.serviceTaskId === null && !service[row.appointmentRequestId])"
          (click)="review(row, true)"
        >
          Approve appointment
        </button>
        <button class="btn btn--outline" [disabled]="busy()" (click)="review(row, false)">
          Decline
        </button>
      </article>
    } @empty {
      @if (!loading()) {
        <p class="muted">No pending requests assigned to you.</p>
      }
    }
    </div>
  </section>`,
})
export class RequestReview {
  private http = inject(HttpClient);
  protected rows = signal<AppointmentRequestRow[]>([]);
  protected services = signal<ServiceOption[]>([]);
  protected loading = signal(false);
  protected busy = signal(false);
  protected error = signal<string | null>(null);
  protected notes: Record<string, string> = {};
  protected service: Record<string, string> = {};
  protected time = fmtMinute;
  ngOnInit() {
    this.load();
    this.http
      .get<ServiceOption[]>('/api/portal/service-options')
      .subscribe({ next: (r) => this.services.set(r), error: () => {} });
  }
  protected load() {
    this.loading.set(true);
    this.error.set(null);
    this.http.get<AppointmentRequestRow[]>('/api/appointment-requests').subscribe({
      next: (r) => {
        this.rows.set(r.filter((x) => x.status === 0));
        this.loading.set(false);
      },
      error: (e: HttpErrorResponse) => {
        this.error.set(problemMessage(e));
        this.loading.set(false);
      },
    });
  }
  protected review(row: AppointmentRequestRow, approve: boolean) {
    this.busy.set(true);
    this.error.set(null);
    this.http
      .post('/api/appointment-requests/' + row.appointmentRequestId + '/review', {
        approve,
        note: this.notes[row.appointmentRequestId] ?? '',
        serviceTaskId: this.service[row.appointmentRequestId] || null,
      })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.load();
        },
        error: (e: HttpErrorResponse) => {
          this.busy.set(false);
          this.error.set(problemMessage(e));
        },
      });
  }
}
