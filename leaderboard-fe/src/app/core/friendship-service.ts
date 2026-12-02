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

export interface FriendshipCard {
  id: number;
  userId: number;
  username: string | null;
  profileImageUrl: string | null;
  activityAt: string;
  state: 'Incoming' | 'Sent' | 'Friends';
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

  getIncoming(): Observable<FriendshipCard[]> {
    return this.http.get<FriendshipCard[]>(`${this.baseUrl}/incoming`);
  }

  getSent(): Observable<FriendshipCard[]> {
    return this.http.get<FriendshipCard[]>(`${this.baseUrl}/sent`);
  }

  getFriends(): Observable<FriendshipCard[]> {
    return this.http.get<FriendshipCard[]>(`${this.baseUrl}/accepted`);
  }

  removeFriend(targetUserId: number): Observable<{ removed: boolean }> {
    return this.http.delete<{ removed: boolean }>(`${this.baseUrl}/${targetUserId}`);
  }
}
