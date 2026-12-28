import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

/**
 * Path segment for the player-safety report API. `environment.apiUrl` already ends
 * in `/api`, so this segment intentionally omits the `api/` prefix. The backend
 * controller is routed at `api/player-safety/reports`; both must resolve to the same
 * endpoint.
 */
export const PLAYER_REPORT_ROUTE = 'player-safety/reports';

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

/** Queue-list projection: no reporter identity or internal note (detail-only). */
export interface PlayerReportQueueItem {
  id: number;
  targetUserId: number;
  gameId?: number | null;
  reason: number;
  note?: string | null;
  status: number;
  submittedAt: string;
  reviewedAt?: string | null;
  closedAt?: string | null;
}

@Injectable({ providedIn: 'root' })
export class PlayerReportService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl =
    `${environment.apiUrl.replace(/\/auth$/, '')}/${PLAYER_REPORT_ROUTE}`;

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

  getAdminQueue(limit = 20, offset = 0): Observable<PlayerReportQueueItem[]> {
    return this.http.get<PlayerReportQueueItem[]>(
      `${this.baseUrl}/admin/queue`,
      { params: { limit, offset } });
  }

  getAdminDetail(reportId: number): Observable<PlayerReportReviewer> {
    return this.http.get<PlayerReportReviewer>(`${this.baseUrl}/admin/${reportId}`);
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
