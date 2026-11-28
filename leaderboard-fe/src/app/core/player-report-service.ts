import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

export interface PlayerReportReporter {
  id: number;
  targetUserId: number;
  reason: number;
  status: number;
  submittedAt: string;
  updatedAt?: string | null;
  closedAt?: string | null;
}

export interface PlayerReportReviewer {
  id: number;
  reporterUserId: number;
  targetUserId: number;
  gameId?: number | null;
  reason: number;
  note?: string | null;
  status: number;
  resolution?: number | null;
  internalNote?: string | null;
  submittedAt: string;
  reviewedAt?: string | null;
  closedAt?: string | null;
}

@Injectable({ providedIn: 'root' })
export class PlayerReportService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl =
    `${environment.apiUrl.replace(/\/auth$/, '')}/player-safety/reports`;

  submit(request: {
    targetUserId: number;
    reason: number;
    note: string | null;
    gameId: number | null;
  }): Observable<{ id: number; status: number; submittedAt: string }> {
    return this.http.post<{ id: number; status: number; submittedAt: string }>(
      this.baseUrl,
      request);
  }

  getMine(): Observable<PlayerReportReporter[]> {
    return this.http.get<PlayerReportReporter[]>(`${this.baseUrl}/mine`);
  }

  updateNote(reportId: number, note: string | null): Observable<PlayerReportReporter> {
    return this.http.put<PlayerReportReporter>(
      `${this.baseUrl}/${reportId}/note`,
      { note });
  }

  withdraw(reportId: number): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(
      `${this.baseUrl}/${reportId}/withdraw`,
      {});
  }

  getAdminQueue(limit = 20, offset = 0): Observable<PlayerReportReviewer[]> {
    return this.http.get<PlayerReportReviewer[]>(
      `${this.baseUrl}/admin/queue`,
      { params: { limit, offset } });
  }

  beginReview(reportId: number): Observable<PlayerReportReviewer> {
    return this.http.post<PlayerReportReviewer>(
      `${this.baseUrl}/admin/${reportId}/begin-review`,
      {});
  }

  closeReport(
    reportId: number,
    resolution: number,
    internalNote: string): Observable<PlayerReportReviewer> {
    return this.http.post<PlayerReportReviewer>(
      `${this.baseUrl}/admin/${reportId}/close`,
      { resolution, internalNote });
  }
}
