import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

export type ConversationStatus = 0 | 1 | 2 | 3;

export interface Conversation {
  id: number;
  counterpartUserId: number;
  counterpartUsername: string | null;
  status: ConversationStatus;
  openingMessage: string;
  createdAt: string;
  acceptedAt: string | null;
  declinedAt: string | null;
  closedAt: string | null;
  lastMessageAt: string | null;
  isRequester: boolean;
  frozen: boolean;
  availability: 'Available' | 'Blocked' | 'Deleted' | 'Closed';
  pausedNotice: string | null;
}

export interface Message {
  id: number;
  conversationId: number;
  senderId: number;
  content: string;
  createdAt: string;
}

export interface MessagePage {
  messages: Message[];
  nextCursor: string | null;
}

@Injectable({ providedIn: 'root' })
export class MessageService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl.replace(/\/auth$/, '')}/conversations`;

  createRequest(targetUserId: number, openingMessage: string): Observable<Conversation> {
    return this.http.post<Conversation>(`${this.baseUrl}/requests`, {
      targetUserId,
      openingMessage,
    });
  }

  getPending(): Observable<Conversation[]> {
    return this.http.get<Conversation[]>(`${this.baseUrl}/pending`);
  }

  getDeclined(): Observable<Conversation[]> {
    return this.http.get<Conversation[]>(`${this.baseUrl}/declined`);
  }

  getAccepted(): Observable<Conversation[]> {
    return this.http.get<Conversation[]>(`${this.baseUrl}/accepted`);
  }

  accept(conversationId: number): Observable<Conversation> {
    return this.http.post<Conversation>(`${this.baseUrl}/${conversationId}/accept`, {});
  }

  decline(conversationId: number): Observable<Conversation> {
    return this.http.post<Conversation>(`${this.baseUrl}/${conversationId}/decline`, {});
  }

  close(conversationId: number): Observable<Conversation> {
    return this.http.post<Conversation>(`${this.baseUrl}/${conversationId}/close`, {});
  }

  send(conversationId: number, content: string): Observable<Message> {
    return this.http.post<Message>(`${this.baseUrl}/${conversationId}/messages`, { content });
  }

  getMessages(conversationId: number, before?: string, limit = 50): Observable<MessagePage> {
    let params = new HttpParams().set('limit', String(limit));
    if (before) {
      params = params.set('before', before);
    }
    return this.http.get<MessagePage>(`${this.baseUrl}/${conversationId}/messages`, { params });
  }
}
