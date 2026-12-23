import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { PlayerReportReporter, PlayerReportService } from '../../core/player-report-service';

@Component({
  selector: 'app-my-reports',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CommonModule, FormsModule],
  template: `
    <main>
      <h1>My reports</h1>
      @if (loading()) {
        <p role="status">Loading reports...</p>
      } @else if (error()) {
        <p role="alert">{{ error() }}</p>
      } @else if (reports().length === 0) {
        <p>You have no reports.</p>
      } @else {
        @for (report of reports(); track report.id) {
          <article>
            <h2>Report #{{ report.id }}</h2>
            <p>Status: {{ statusLabel(report.status) }}</p>
            @if (report.status === 0) {
              <label [for]="'note-' + report.id">Note</label>
              <textarea
                [id]="'note-' + report.id"
                maxlength="500"
                [(ngModel)]="notes[report.id]"
                [disabled]="saving()"></textarea>
              <button type="button" [disabled]="saving()" (click)="save(report)">
                {{ saving() ? 'Saving...' : 'Update note' }}
              </button>
            }
            @if (report.status === 0) {
              <button type="button" [disabled]="saving()" (click)="withdraw(report)">
                Withdraw report
              </button>
            }
          </article>
        }
      }
    </main>
  `
})
export class MyReportsComponent implements OnInit {
  private readonly service = inject(PlayerReportService);
  readonly reports = signal<PlayerReportReporter[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  readonly notes: Record<number, string> = {};

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.service.getMine().subscribe({
      next: reports => {
        this.reports.set(reports);
        reports.forEach(report => this.notes[report.id] = '');
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Unable to load reports.');
        this.loading.set(false);
      }
    });
  }

  save(report: PlayerReportReporter): void {
    this.saving.set(true);
    this.service.updateNote(report.id, this.notes[report.id] || null).subscribe({
      next: updated => {
        this.reports.update(items =>
          items.map(item => item.id === updated.id ? updated : item));
        this.saving.set(false);
      },
      error: () => {
        this.error.set('Unable to update the report.');
        this.saving.set(false);
      }
    });
  }

  withdraw(report: PlayerReportReporter): void {
    this.saving.set(true);
    this.service.withdraw(report.id).subscribe({
      next: () => {
        this.reports.update(items =>
          items.map(item => item.id === report.id
            ? { ...item, status: 2, closedAt: new Date().toISOString() }
            : item));
        this.saving.set(false);
      },
      error: () => {
        this.error.set('Unable to withdraw the report.');
        this.saving.set(false);
      }
    });
  }

  statusLabel(status: number): string {
    return status === 0 ? 'New' : status === 1 ? 'In review' : 'Closed';
  }
}
