import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../core/auth-service';
import { Game, GameService } from '../core/game-service';
import { ModerationService } from '../core/moderation-service';
import {
  GameForumPost,
  GameForumReport,
  GameForumService
} from '../core/game-forum-service';

@Component({
  selector: 'app-game-forum',
  imports: [CommonModule, ReactiveFormsModule, RouterLink],
  templateUrl: './game-forum.html',
  styleUrl: './game-forum.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class GameForumComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);
  private readonly gameService = inject(GameService);
  private readonly forumService = inject(GameForumService);
  private readonly moderationService = inject(ModerationService);
  readonly authService = inject(AuthService);

  readonly game = signal<Game | null>(null);
  readonly posts = signal<GameForumPost[]>([]);
  readonly reports = signal<GameForumReport[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly success = signal<string | null>(null);
  readonly canModerate = signal(false);
  readonly replyPostId = signal<number | null>(null);
  readonly reportPostId = signal<number | null>(null);
  readonly loadingMorePosts = signal(false);
  readonly hasMorePosts = signal(false);
  readonly replyOffsets = signal<Record<number, number>>({});
  readonly hasMoreReplies = signal<Record<number, boolean>>({});
  readonly loadingReplies = signal<Record<number, boolean>>({});

  private readonly pageSize = 20;

  readonly postForm = this.fb.group({
    title: ['', [Validators.maxLength(200)]],
    content: ['', [Validators.required, Validators.maxLength(5000)]]
  });

  readonly replyForm = this.fb.group({
    content: ['', [Validators.required, Validators.maxLength(5000)]]
  });

  readonly reportForm = this.fb.group({
    reason: [3, [Validators.required]],
    note: ['', [Validators.maxLength(500)]]
  });

  readonly reviewForm = this.fb.group({
    note: ['', [Validators.maxLength(500)]]
  });

  readonly gameId = Number(this.route.snapshot.paramMap.get('id'));

  ngOnInit(): void {
    if (!Number.isInteger(this.gameId) || this.gameId <= 0) {
      this.error.set('Invalid game ID');
      this.loading.set(false);
      return;
    }

    this.gameService.getGameById(this.gameId).subscribe({
      next: game => this.game.set(game),
      error: () => this.error.set('Failed to load the game')
    });
    this.loadPosts();

    if (this.authService.isAuthenticated()) {
      this.moderationService.canModerate(this.gameId).subscribe({
        next: result => {
          this.canModerate.set(result.canModerate || this.authService.hasRole('Admin'));
          if (this.canModerate()) this.loadReports();
        },
        error: () => this.canModerate.set(this.authService.hasRole('Admin'))
      });
    }
  }

  loadPosts(): void {
    this.loading.set(true);
    this.error.set(null);
    this.forumService.getPosts(this.gameId, this.pageSize, 0).subscribe({
      next: posts => {
        this.posts.set(posts);
        this.hasMorePosts.set(posts.length === this.pageSize);
        this.loading.set(false);
        posts.forEach(post => this.loadReplies(post.id, true));
      },
      error: () => {
        this.error.set('Failed to load forum posts');
        this.loading.set(false);
      }
    });
  }

  loadMorePosts(): void {
    if (this.loadingMorePosts() || !this.hasMorePosts()) return;
    this.loadingMorePosts.set(true);
    this.forumService.getPosts(this.gameId, this.pageSize, this.posts().length).subscribe({
      next: posts => {
        this.posts.update(items => [...items, ...posts]);
        this.hasMorePosts.set(posts.length === this.pageSize);
        this.loadingMorePosts.set(false);
        posts.forEach(post => this.loadReplies(post.id, true));
      },
      error: () => {
        this.error.set('Failed to load more forum posts');
        this.loadingMorePosts.set(false);
      }
    });
  }

  loadReplies(postId: number, reset = false): void {
    if (!reset && this.loadingReplies()[postId]) return;
    const offset = reset ? 0 : (this.replyOffsets()[postId] ?? 0);
    this.loadingReplies.update(items => ({ ...items, [postId]: true }));
    this.forumService.getReplies(this.gameId, postId, this.pageSize, offset).subscribe({
      next: replies => {
        const chronologicalReplies = [...replies].reverse();
        this.posts.update(items => items.map(post => post.id === postId
          ? {
              ...post,
              replies: reset
                ? chronologicalReplies
                : [...chronologicalReplies.filter(reply =>
                    !post.replies.some(existing => existing.id === reply.id)), ...post.replies]
            }
          : post));
        this.replyOffsets.update(items => ({ ...items, [postId]: offset + replies.length }));
        this.hasMoreReplies.update(items => ({ ...items, [postId]: replies.length === this.pageSize }));
        this.loadingReplies.update(items => ({ ...items, [postId]: false }));
      },
      error: () => {
        this.loadingReplies.update(items => ({ ...items, [postId]: false }));
      }
    });
  }

  createPost(): void {
    if (this.postForm.invalid) return;
    const title = this.postForm.value.title?.trim() || null;
    const content = this.postForm.value.content?.trim() || '';
    this.forumService.createPost(this.gameId, title, content).subscribe({
      next: post => {
        this.posts.update(items => [post, ...items]);
        this.postForm.reset({ title: '', content: '' });
        this.success.set('Post created.');
      },
      error: err => this.error.set(err?.error?.message ?? 'Failed to create the post')
    });
  }

  openReply(postId: number): void {
    this.replyPostId.set(this.replyPostId() === postId ? null : postId);
  }

  createReply(postId: number): void {
    if (this.replyForm.invalid) return;
    const content = this.replyForm.value.content?.trim() || '';
    this.forumService.createReply(this.gameId, postId, content).subscribe({
      next: reply => {
        this.posts.update(items => items.map(post =>
          post.id === postId ? { ...post, replies: [...post.replies, reply] } : post));
        this.replyPostId.set(null);
        this.replyForm.reset({ content: '' });
        this.success.set('Reply added.');
      },
      error: err => this.error.set(err?.error?.message ?? 'Failed to add the reply')
    });
  }

  reportPost(postId: number): void {
    if (this.reportForm.invalid) return;
    const reason = Number(this.reportForm.value.reason);
    const note = this.reportForm.value.note?.trim() || null;
    this.forumService.reportPost(this.gameId, postId, reason, note).subscribe({
      next: () => {
        this.success.set('Post reported.');
        this.reportPostId.set(null);
        this.reportForm.reset({ reason: 3, note: '' });
      },
      error: err => this.error.set(err?.error?.message ?? 'Failed to report the post')
    });
  }

  loadReports(): void {
    this.forumService.getReportQueue(this.gameId).subscribe({
      next: reports => this.reports.set(reports),
      error: () => this.error.set('Failed to load forum reports')
    });
  }

  hidePost(postId: number): void {
    this.forumService.hidePost(this.gameId, postId, null).subscribe({
      next: () => {
        this.posts.update(items => items.filter(post => post.id !== postId));
        this.loadReports();
      },
      error: err => this.error.set(err?.error?.message ?? 'Failed to hide the post')
    });
  }

  removePost(postId: number): void {
    this.forumService.removePost(this.gameId, postId, null).subscribe({
      next: () => {
        this.posts.update(items => items.filter(post => post.id !== postId));
        this.loadReports();
      },
      error: err => this.error.set(err?.error?.message ?? 'Failed to remove the post')
    });
  }

  hidePostFromQueue(reportId: number): void {
    this.reviewReport(reportId, 1);
  }

  removePostFromQueue(reportId: number): void {
    this.reviewReport(reportId, 2);
  }

  closeReportWithoutAction(reportId: number): void {
    this.reviewReport(reportId, 0);
  }

  private reviewReport(reportId: number, resolution: number): void {
    const note = this.reviewForm.value.note?.trim() || null;
    this.forumService.reviewReport(this.gameId, reportId, resolution, note).subscribe({
      next: () => {
        this.reports.update(items => items.filter(report => report.id !== reportId));
        this.reviewForm.reset({ note: '' });
        this.success.set('Report resolved.');
        this.loadReports();
      },
      error: err => this.error.set(err?.error?.message ?? 'Failed to resolve the report')
    });
  }

  reportReason(reason: number): string {
    return ['Spam', 'Harassment', 'Inappropriate content', 'Other'][reason] ?? 'Other';
  }

  reportStatus(status: number): string {
    return ['Open', 'In review', 'Closed'][status] ?? 'Unknown';
  }
}
