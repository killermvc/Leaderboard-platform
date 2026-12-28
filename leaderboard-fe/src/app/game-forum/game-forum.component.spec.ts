import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';

import { GameForumComponent } from './game-forum';
import {
  GameForumPost,
  GameForumReport,
  GameForumService
} from '../core/game-forum-service';
import { AuthService } from '../core/auth-service';
import { Game, GameService } from '../core/game-service';
import { ModerationService } from '../core/moderation-service';

describe('GameForumComponent', () => {
  let fixture: ComponentFixture<GameForumComponent>;
  let component: GameForumComponent;
  let forumService: jasmine.SpyObj<GameForumService>;
  let authenticated: boolean;
  let isAdmin: boolean;

  const game: Game = {
    id: 3,
    name: 'Forum Game',
    description: 'Test game',
    isSubmitAllowed: true
  };
  const post: GameForumPost = {
    id: 11,
    gameId: 3,
    author: { id: 8, username: 'Player' },
    title: 'Post',
    content: 'Forum body',
    createdAt: '2026-01-01T00:00:00Z',
    status: 0,
    replies: []
  };
  const report: GameForumReport = {
    id: 21,
    reporterUserId: 8,
    gameId: 3,
    postId: 11,
    postTitle: 'Post',
    postContent: 'Forum body',
    postStatus: 0,
    reason: 3,
    note: 'Review this',
    status: 0,
    createdAt: '2026-01-01T00:00:00Z'
  };

  beforeEach(async () => {
    authenticated = false;
    isAdmin = false;
    forumService = jasmine.createSpyObj<GameForumService>(
      'GameForumService',
      ['getPosts', 'getReplies', 'createPost', 'createReply', 'reportPost', 'getReportQueue',
       'getReportDetail', 'reviewReport', 'hidePost', 'removePost']);
    forumService.getPosts.and.returnValue(of([post]));
    forumService.getReplies.and.returnValue(of([]));
    forumService.createPost.and.returnValue(of(post));
    forumService.createReply.and.returnValue(of({
      id: 12,
      gameId: 3,
      postId: 11,
      author: { id: 8, username: 'Player' },
      content: 'Reply',
      createdAt: '2026-01-01T00:00:00Z',
      status: 0
    }));
    forumService.reportPost.and.returnValue(of(report));
    forumService.getReportQueue.and.returnValue(of([report]));
    forumService.getReportDetail.and.returnValue(of(report));
    forumService.reviewReport.and.returnValue(of(report));
    forumService.hidePost.and.returnValue(of(post));
    forumService.removePost.and.returnValue(of({ ...post, status: 2 }));

    await TestBed.configureTestingModule({
      imports: [GameForumComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: { get: (key: string) => key === 'id' ? '3' : null } } }
        },
        {
          provide: GameService,
          useValue: { getGameById: jasmine.createSpy('getGameById').and.returnValue(of(game)) }
        },
        { provide: GameForumService, useValue: forumService },
        {
          provide: AuthService,
          useValue: {
            isAuthenticated: () => authenticated,
            hasRole: (role: string) => isAdmin && role === 'Admin'
          }
        },
        {
          provide: ModerationService,
          useValue: {
            canModerate: jasmine.createSpy('canModerate').and.returnValue(of({ canModerate: false }))
          }
        }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(GameForumComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('loads public feed and renders an empty state', () => {
    expect(component.posts()).toEqual([post]);
    component.posts.set([]);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('No posts yet.');
  });

  it('restricts posting and reply controls when signed out', () => {
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Sign in');
    expect(component.authService.isAuthenticated()).toBeFalse();
  });

  it('submits a post report for a signed-in user', () => {
    authenticated = true;
    component.reportPostId.set(post.id);
    component.reportForm.setValue({ reason: 3, note: 'Review this' });
    component.reportPost(post.id);

    expect(forumService.reportPost).toHaveBeenCalledWith(3, 11, 3, 'Review this');
  });

  it('shows report queue and hide/remove controls for moderators', () => {
    isAdmin = true;
    component.canModerate.set(true);
    component.reports.set([report]);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Forum report queue');
    expect(fixture.nativeElement.textContent).toContain('Other');
    expect(fixture.nativeElement.textContent).toContain('Forum body');
    expect(fixture.nativeElement.textContent).toContain('No action');
    expect(fixture.nativeElement.textContent).toContain('Hide');
    expect(fixture.nativeElement.textContent).toContain('Remove');

    component.hidePost(post.id);
    expect(forumService.hidePost).toHaveBeenCalledWith(3, 11, null);
  });

  it('resolves a report with no action and refreshes the queue', () => {
    isAdmin = true;
    component.canModerate.set(true);
    component.reports.set([report]);
    component.reviewForm.setValue({ note: 'False positive' });

    component.closeReportWithoutAction(report.id);

    expect(forumService.reviewReport).toHaveBeenCalledWith(3, 21, 0, 'False positive');
  });

  it('resolves reports by hiding or removing the post', () => {
    component.hidePostFromQueue(report.id);
    expect(forumService.reviewReport).toHaveBeenCalledWith(3, 21, 1, null);

    component.removePostFromQueue(report.id);
    expect(forumService.reviewReport).toHaveBeenCalledWith(3, 21, 2, null);
  });

  it('surfaces a report resolution failure', () => {
    forumService.reviewReport.and.returnValue(throwError(() => ({
      error: { message: 'Resolution failed' }
    })));

    component.closeReportWithoutAction(report.id);

    expect(component.error()).toBe('Resolution failed');
  });
});
