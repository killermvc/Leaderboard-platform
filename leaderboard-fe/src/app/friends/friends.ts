import { ChangeDetectionStrategy, Component, OnInit, inject, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { FriendshipService, FriendshipCard } from '../core/friendship-service';
import { AuthService } from '../core/auth-service';

type FriendView = 'incoming' | 'sent' | 'friends';

@Component({
  selector: 'app-friends',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './friends.html',
  styleUrl: './friends.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FriendsComponent implements OnInit {
  private friendshipService = inject(FriendshipService);
  private router = inject(Router);
  private auth = inject(AuthService);

  view = signal<FriendView>('friends');
  items = signal<FriendshipCard[]>([]);
  loading = signal<boolean>(false);
  error = signal<string | null>(null);

  pendingRemoval = signal<FriendshipCard | null>(null);
  removing = signal<boolean>(false);

  ownId = this.auth.currentUserIdSig;

  isEmpty = computed(() => !this.loading() && this.items().length === 0);

  ngOnInit(): void {
    this.loadView(this.view());
  }

  setView(next: FriendView): void {
    this.view.set(next);
    this.loadView(next);
  }

  loadView(view: FriendView): void {
    this.loading.set(true);
    this.error.set(null);
    const request =
      view === 'incoming'
        ? this.friendshipService.getIncoming()
        : view === 'sent'
          ? this.friendshipService.getSent()
          : this.friendshipService.getFriends();
    request.subscribe({
      next: (cards) => {
        this.items.set(cards ?? []);
        this.loading.set(false);
      },
      error: (err) => {
        console.error('Failed to load friendships', err);
        this.error.set('Failed to load friendships.');
        this.loading.set(false);
      },
    });
  }

  viewProfile(userId: number): void {
    this.router.navigate(['/user', userId]);
  }

  requestRemoval(item: FriendshipCard): void {
    this.pendingRemoval.set(item);
  }

  cancelRemoval(): void {
    this.pendingRemoval.set(null);
  }

  confirmRemoval(): void {
    const item = this.pendingRemoval();
    if (!item) return;
    this.removing.set(true);
    this.friendshipService.removeFriend(item.userId).subscribe({
      next: () => {
        this.items.update((list) => list.filter((entry) => entry.id !== item.id));
        this.pendingRemoval.set(null);
        this.removing.set(false);
      },
      error: (err) => {
        console.error('Failed to remove friend', err);
        this.removing.set(false);
      },
    });
  }
}

// Aliases for compatibility with possible import names.
export { FriendsComponent as Friends };
export { FriendsComponent as FriendsPage };
