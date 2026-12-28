import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

export interface GameForumAuthor {
  id: number;
  username?: string | null;
}

export interface GameForumReply {
  id: number;
  gameId: number;
  postId: number;
  author: GameForumAuthor;
  content: string;
  createdAt: string;
  updatedAt?: string | null;
  status: number;
}

export interface GameForumPost {
  id: number;
  gameId: number;
  author: GameForumAuthor;
  title?: string | null;
  content: string;
  createdAt: string;
  updatedAt?: string | null;
  status: number;
  replies: GameForumReply[];
}

export interface GameForumReport {
  id: number;
  reporterUserId: number;
  gameId: number;
  postId: number;
  postTitle?: string | null;
  postContent: string;
  postStatus: number;
  reason: number;
  note?: string | null;
  status: number;
  reviewedByUserId?: number | null;
  resolution?: number | null;
  resolutionNote?: string | null;
  createdAt: string;
  reviewedAt?: string | null;
  closedAt?: string | null;
}

@Injectable({ providedIn: 'root' })
export class GameForumService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl.replace(/\/auth$/, '')}/games`;

  getPosts(gameId: number, limit = 20, offset = 0): Observable<GameForumPost[]> {
    return this.http.get<GameForumPost[]>(
      `${this.baseUrl}/${gameId}/forum/posts`,
      { params: { limit, offset } });
  }

  getReplies(gameId: number, postId: number, limit = 20, offset = 0): Observable<GameForumReply[]> {
    return this.http.get<GameForumReply[]>(
      `${this.baseUrl}/${gameId}/forum/posts/${postId}/replies`,
      { params: { limit, offset } });
  }

  createPost(gameId: number, title: string | null, content: string): Observable<GameForumPost> {
    return this.http.post<GameForumPost>(
      `${this.baseUrl}/${gameId}/forum/posts`,
      { title, content });
  }

  createReply(gameId: number, postId: number, content: string): Observable<GameForumReply> {
    return this.http.post<GameForumReply>(
      `${this.baseUrl}/${gameId}/forum/posts/${postId}/replies`,
      { content });
  }

  reportPost(gameId: number, postId: number, reason: number, note: string | null): Observable<GameForumReport> {
    return this.http.post<GameForumReport>(
      `${this.baseUrl}/${gameId}/forum/posts/${postId}/report`,
      { reason, note });
  }

  getReportQueue(gameId: number, limit = 20, offset = 0): Observable<GameForumReport[]> {
    return this.http.get<GameForumReport[]>(
      `${this.baseUrl}/${gameId}/forum/reports`,
      { params: { limit, offset } });
  }

  getReportDetail(gameId: number, reportId: number): Observable<GameForumReport> {
    return this.http.get<GameForumReport>(
      `${this.baseUrl}/${gameId}/forum/reports/${reportId}`);
  }

  reviewReport(
    gameId: number,
    reportId: number,
    resolution: number,
    note: string | null): Observable<GameForumReport> {
    return this.http.post<GameForumReport>(
      `${this.baseUrl}/${gameId}/forum/reports/${reportId}/review`,
      { resolution, note });
  }

  hidePost(gameId: number, postId: number, note: string | null): Observable<GameForumPost> {
    return this.http.post<GameForumPost>(
      `${this.baseUrl}/${gameId}/forum/posts/${postId}/hide`,
      { note });
  }

  removePost(gameId: number, postId: number, note: string | null): Observable<GameForumPost> {
    return this.http.post<GameForumPost>(
      `${this.baseUrl}/${gameId}/forum/posts/${postId}/remove`,
      { note });
  }
}
