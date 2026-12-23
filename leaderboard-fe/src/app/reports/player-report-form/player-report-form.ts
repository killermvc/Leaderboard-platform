import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PlayerReportService } from '../../core/player-report-service';

interface PlayerReportReceipt {
  id: number;
  status: number;
  submittedAt: string;
}

@Component({
  selector: 'app-player-report-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CommonModule, ReactiveFormsModule],
  template: `
    <main class="report-page" aria-labelledby="report-title">
      <h1 id="report-title">Report player</h1>
      @if (receipt()) {
        <div class="success" role="status">
          Report submitted. Receipt #{{ receipt()!.id }}.
        </div>
      } @else {
        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <label for="reason">Reason</label>
          <select id="reason" formControlName="reason">
            <option value="" disabled>Select a reason</option>
            <option value="0">Harassment</option>
            <option value="1">Hate or discrimination</option>
            <option value="2">Threats</option>
            <option value="3">Spam or scam</option>
            <option value="4">Impersonation</option>
            <option value="5">Other</option>
          </select>

          <label for="note">Optional note</label>
          <textarea id="note" formControlName="note" maxlength="500" rows="5"></textarea>
          <small>{{ form.controls.note.value.length }}/500</small>

          @if (error()) {
            <p class="error" role="alert">{{ error() }}</p>
          }

          <button type="submit" [disabled]="submitting() || form.invalid">
            {{ submitting() ? 'Submitting...' : 'Submit report' }}
          </button>
        </form>
      }
    </main>
  `,
  styles: `
    .report-page { max-width: 640px; margin: 2rem auto; padding: 1rem; }
    form { display: grid; gap: .75rem; }
    select, textarea, button { font: inherit; }
    select, textarea { width: 100%; box-sizing: border-box; }
    .error { color: #b00020; }
    .success { border: 1px solid #2e7d32; padding: 1rem; }
  `
})
export class PlayerReportFormComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly reportService = inject(PlayerReportService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly submitting = signal(false);
  readonly error = signal<string | null>(null);
  readonly receipt = signal<PlayerReportReceipt | null>(null);

  readonly form = this.formBuilder.nonNullable.group({
    reason: ['', [Validators.required]],
    note: ['', [Validators.maxLength(500)]]
  });

  submit(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }

    const targetUserId = Number(this.route.snapshot.paramMap.get('id'));
    if (!Number.isInteger(targetUserId) || targetUserId <= 0) {
      this.error.set('Invalid report target.');
      return;
    }

    const raw = this.form.getRawValue();
    const gameIdParam = this.route.snapshot.queryParamMap.get('gameId');
    const parsedGameId = gameIdParam !== null ? Number(gameIdParam) : null;
    const gameId = parsedGameId !== null && Number.isInteger(parsedGameId) && parsedGameId > 0
      ? parsedGameId
      : null;
    this.submitting.set(true);
    this.error.set(null);
    this.reportService.submit({
        targetUserId,
        reason: Number(raw.reason),
        note: raw.note.trim() || null,
        gameId
      }).subscribe({
      next: receipt => {
        this.receipt.set(receipt);
        this.submitting.set(false);
      },
      error: () => {
        this.error.set('Unable to submit the report. Please try again.');
        this.submitting.set(false);
      }
    });
  }

  cancel(): void {
    this.router.navigate(['/']);
  }
}
