import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { GameForumService } from './game-forum-service';
import { environment } from '../../environments/environment';

describe('GameForumService', () => {
  let service: GameForumService;
  let http: HttpTestingController;
  const baseUrl = `${environment.apiUrl.replace(/\/auth$/, '')}/games/3/forum`;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule],
      providers: [GameForumService]
    });
    service = TestBed.inject(GameForumService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads a public game-scoped feed with pagination', () => {
    service.getPosts(3, 20, 40).subscribe();
    const req = http.expectOne(`${baseUrl}/posts?limit=20&offset=40`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('loads bounded replies for a post', () => {
    service.getReplies(3, 1, 20, 20).subscribe();
    const req = http.expectOne(`${baseUrl}/posts/1/replies?limit=20&offset=20`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('creates posts and flat replies', () => {
    service.createPost(3, 'Title', 'Body').subscribe();
    const post = http.expectOne(`${baseUrl}/posts`);
    expect(post.request.method).toBe('POST');
    expect(post.request.body).toEqual({ title: 'Title', content: 'Body' });
    post.flush({ id: 1, gameId: 3, author: { id: 8 }, content: 'Body', createdAt: 'now', status: 0, replies: [] });

    service.createReply(3, 1, 'Reply').subscribe();
    const reply = http.expectOne(`${baseUrl}/posts/1/replies`);
    expect(reply.request.method).toBe('POST');
    expect(reply.request.body).toEqual({ content: 'Reply' });
    reply.flush({ id: 2, gameId: 3, postId: 1, author: { id: 8 }, content: 'Reply', createdAt: 'now', status: 0 });
  });

  it('reports and moderates a post', () => {
    service.reportPost(3, 1, 3, 'note').subscribe();
    const report = http.expectOne(`${baseUrl}/posts/1/report`);
    expect(report.request.method).toBe('POST');
    expect(report.request.body).toEqual({ reason: 3, note: 'note' });
    report.flush({ id: 1 });

    service.hidePost(3, 1, null).subscribe();
    const hide = http.expectOne(`${baseUrl}/posts/1/hide`);
    expect(hide.request.method).toBe('POST');
    hide.flush({ id: 1 });

    service.reviewReport(3, 1, 0, 'False positive').subscribe();
    const review = http.expectOne(`${baseUrl}/reports/1/review`);
    expect(review.request.method).toBe('POST');
    expect(review.request.body).toEqual({ resolution: 0, note: 'False positive' });
    review.flush({ id: 1 });
  });
});
