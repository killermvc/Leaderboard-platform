import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  PlayerReportQueueItem,
  PlayerReportReviewer,
  PlayerReportService
} from '../../core/player-report-service';

@Component({
  selector: 'app-admin-report-queue',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CommonModule, FormsModule],
  template: `
    <main>
      <h1>Player report queue</h1>
      @if (loading()) {
        <p role="status">Loading reports...</p>
      } @else if (error()) {
        <p role="alert">{{ error() }}</p>
      } @else if (reports().length === 0) {
        <p>No reports are available.</p>
      } @else {
        @for (report of reports(); track report.id) {
          <article>
            <h2>Report #{{ report.id }}</h2>
            <p>Status: {{ statusLabel(report.status) }}</p>
            <p>Target user ID: {{ report.targetUserId }}</p>
            <p>Reason: {{ reasonLabel(report.reason) }}</p>
            @if (report.note) {
              <p>Reporter note: {{ report.note }}</p>
            }
            @if (report.gameId) {
              <p>Game ID: {{ report.gameId }}</p>
            }
            <p>Submitted: {{ report.submittedAt }}</p>

            <button type="button" (click)="showDetail(report)">View details</button>

            @if (detail()?.id === report.id) {
              <section class="detail" aria-label="Report detail">
                <p>Reporter user ID: {{ detail()!.reporterUserId }}</p>
                @if (detail()!.internalNote) {
                  <p>Internal note: {{ detail()!.internalNote }}</p>
                }
                @if (detail()!.resolution !== null && detail()!.resolution !== undefined) {
                  <p>Resolution: {{ resolutionLabel(detail()!.resolution!) }}</p>
                }
              </section>
            }

            @if (report.status === 0) {
              <button type="button" (click)="beginReview(report)">Begin review</button>
            }
            @if (report.status === 1) {
              <label [for]="'resolution-' + report.id">Resolution</label>
              <select [id]="'resolution-' + report.id" [(ngModel)]="resolution[report.id]">
                <option [ngValue]="0">No action</option>
                <option [ngValue]="1">Action taken</option>
              </select>
              <label [for]="'note-' + report.id">Internal note</label>
              <textarea [id]="'note-' + report.id" [(ngModel)]="internalNotes[report.id]"></textarea>
              <button type="button" (click)="closeReport(report)">Close report</button>
            }
          </article>
        }

        <nav aria-label="Queue pagination">
          <button type="button" [disabled]="offset() === 0" (click)="previousPage()">Previous</button>
          <span>Page {{ pageNumber() }}</span>
          <button type="button" [disabled]="!hasNext()" (click)="nextPage()">Next</button>
        </nav>
      }
    </main>
  `
})
export class AdminReportQueueComponent implements OnInit {
  private readonly service = inject(PlayerReportService);
  readonly reports = signal<PlayerReportQueueItem[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly detail = signal<PlayerReportReviewer | null>(null);
  readonly pageSize = 20;
  readonly offset = signal(0);
  readonly hasNext = signal(false);
  readonly resolution: Record<number, number> = {};
  readonly internalNotes: Record<number, string> = {};

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.detail.set(null);
    this.service.getAdminQueue(this.pageSize, this.offset()).subscribe({
      next: reports => {
        this.reports.set(reports);
        this.hasNext.set(reports.length === this.pageSize);
        reports.forEach(report => {
          this.resolution[report.id] = 0;
          this.internalNotes[report.id] = '';
        });
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Unable to load the report queue.');
        this.loading.set(false);
      }
    });
  }

  pageNumber(): number {
    return Math.floor(this.offset() / this.pageSize) + 1;
  }

  nextPage(): void {
    if (!this.hasNext()) return;
    this.offset.update(value => value + this.pageSize);
    this.load();
  }

  previousPage(): void {
    if (this.offset() === 0) return;
    this.offset.update(value => Math.max(0, value - this.pageSize));
    this.load();
  }

  showDetail(report: PlayerReportQueueItem): void {
    this.service.getAdminDetail(report.id).subscribe({
      next: detail => this.detail.set(detail),
      error: () => this.error.set('Unable to load report detail.')
    });
  }

  beginReview(report: PlayerReportQueueItem): void {
    this.service.beginReview(report.id).subscribe({
      next: updated => this.replace(updated),
      error: () => this.error.set('Unable to begin review.')
    });
  }

  closeReport(report: PlayerReportQueueItem): void {
    const internalNote = this.internalNotes[report.id]?.trim();
    if (!internalNote) {
      this.error.set('An internal close note is required.');
      return;
    }
    this.service.closeReport(report.id, this.resolution[report.id], internalNote).subscribe({
      next: updated => this.replace(updated),
      error: () => this.error.set('Unable to close the report.')
    });
  }

  private replace(updated: PlayerReportReviewer): void {
    this.reports.update(items =>
      items.map(item => item.id === updated.id ? updated : item));
  }

  statusLabel(status: number): string {
    return status === 0 ? 'New' : status === 1 ? 'In review' : 'Closed';
  }

  reasonLabel(reason: number): string {
    switch (reason) {
      case 0: return 'Harassment';
      case 1: return 'Hate or discrimination';
      case 2: return 'Threats';
      case 3: return 'Spam or scam';
      case 4: return 'Impersonation';
      default: return 'Other';
    }
  }

  resolutionLabel(resolution: number): string {
    return resolution === 1 ? 'Action taken' : 'No action';
  }
}
