import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

export interface FriendRequestReceipt {
  id: number;
  senderUserId: number;
  recipientUserId: number;
  status: 'Pending';
  sentAt: string;
}

@Injectable({ providedIn: 'root' })
export class FriendshipService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl.replace(/\/auth$/, '')}/friends`;

  createRequest(targetUserId: number): Observable<FriendRequestReceipt> {
    return this.http.post<FriendRequestReceipt>(`${this.baseUrl}/requests`, { targetUserId });
  }

  acceptRequest(requestId: number): Observable<FriendRequestReceipt> {
    return this.http.post<FriendRequestReceipt>(`${this.baseUrl}/requests/${requestId}/accept`, {});
  }

  declineRequest(requestId: number): Observable<FriendRequestReceipt> {
    return this.http.post<FriendRequestReceipt>(`${this.baseUrl}/requests/${requestId}/decline`, {});
  }

  cancelRequest(requestId: number): Observable<FriendRequestReceipt> {
    return this.http.post<FriendRequestReceipt>(`${this.baseUrl}/requests/${requestId}/cancel`, {});
  }

  blockPlayer(targetUserId: number): Observable<{ blocked: boolean }> {
    return this.http.post<{ blocked: boolean }>(`${this.baseUrl}/blocks/${targetUserId}`, {});
  }

  unblockPlayer(targetUserId: number): Observable<{ blocked: boolean }> {
    return this.http.delete<{ blocked: boolean }>(`${this.baseUrl}/blocks/${targetUserId}`);
  }
}
