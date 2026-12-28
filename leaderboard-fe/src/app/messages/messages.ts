import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Conversation, Message, MessageService } from '../core/message-service';

type MessageView = 'pending' | 'declined' | 'accepted';

@Component({
  selector: 'app-messages',
  imports: [CommonModule, ReactiveFormsModule, RouterLink],
  templateUrl: './messages.html',
  styleUrl: './messages.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MessagesComponent implements OnInit {
  private readonly messageService = inject(MessageService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  view = signal<MessageView>('accepted');
  pending = signal<Conversation[]>([]);
  declined = signal<Conversation[]>([]);
  accepted = signal<Conversation[]>([]);
  selected = signal<Conversation | null>(null);
  messages = signal<Message[]>([]);
  nextCursor = signal<string | null>(null);
  loading = signal(false);
  loadingOlder = signal(false);
  error = signal<string | null>(null);
  isEmpty = computed(() => {
    const items = this.view() === 'pending'
      ? this.pending()
      : this.view() === 'declined'
        ? this.declined()
        : this.accepted();
    return !this.loading() && items.length === 0;
  });
  messageControl = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(2000)],
  });

  private routeVersion = 0;
  private olderRequestInFlight = false;

  ngOnInit(): void {
    this.loadLists();
    this.route.paramMap.subscribe(params => {
      const routeVersion = ++this.routeVersion;
      const id = Number(params.get('id'));
      this.selected.set(null);
      this.messages.set([]);
      this.nextCursor.set(null);
      this.error.set(null);
      this.loadingOlder.set(false);
      this.olderRequestInFlight = false;
      if (Number.isInteger(id) && id > 0) {
        this.loadConversation(id, routeVersion);
      } else {
        this.loading.set(false);
      }
    });
  }

  setView(view: MessageView): void {
    this.view.set(view);
    this.router.navigate(['/messages']);
  }

  loadLists(): void {
    this.loading.set(true);
    this.error.set(null);
    this.messageService.getPending().subscribe({
      next: pending => this.pending.set(pending ?? []),
      error: () => this.error.set('Failed to load message requests.')
    });
    this.messageService.getDeclined().subscribe({
      next: declined => this.declined.set(declined ?? []),
      error: () => this.error.set('Failed to load declined requests.')
    });
    this.messageService.getAccepted().subscribe({
      next: accepted => {
        this.accepted.set(accepted ?? []);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Failed to load conversations.');
        this.loading.set(false);
      }
    });
  }

  openConversation(conversation: Conversation): void {
    this.router.navigate(['/messages', conversation.id]);
  }

  loadConversation(id: number, routeVersion = this.routeVersion): void {
    this.loading.set(true);
    this.error.set(null);
    this.messageService.getAccepted().subscribe({
      next: accepted => {
        if (routeVersion !== this.routeVersion) return;
        const conversation = accepted.find(item => item.id === id) ?? null;
        this.selected.set(conversation);
        if (conversation) {
          this.view.set('accepted');
          this.loadOlder(id, undefined, routeVersion);
        } else {
          this.error.set('Conversation unavailable.');
          this.loading.set(false);
        }
      },
      error: () => {
        if (routeVersion !== this.routeVersion) return;
        this.error.set('Failed to load conversation.');
        this.loading.set(false);
      }
    });
  }

  loadOlder(conversationId: number, before?: string, routeVersion = this.routeVersion): void {
    if (this.olderRequestInFlight) return;
    this.olderRequestInFlight = true;
    this.loadingOlder.set(true);
    this.messageService.getMessages(conversationId, before).subscribe({
      next: page => {
        if (routeVersion !== this.routeVersion || this.selected()?.id !== conversationId) {
          return;
        }
        const existingIds = new Set(this.messages().map(message => message.id));
        const olderMessages = page.messages.filter(message => {
          if (existingIds.has(message.id) || message.conversationId !== conversationId) return false;
          existingIds.add(message.id);
          return true;
        });
        this.messages.update(current => [...olderMessages, ...current]);
        this.nextCursor.set(page.nextCursor);
        this.loading.set(false);
        this.olderRequestInFlight = false;
        this.loadingOlder.set(false);
      },
      error: () => {
        if (routeVersion !== this.routeVersion || this.selected()?.id !== conversationId) {
          return;
        }
        this.error.set('Message history is unavailable.');
        this.loading.set(false);
        this.olderRequestInFlight = false;
        this.loadingOlder.set(false);
      }
    });
  }

  send(): void {
    const conversation = this.selected();
    if (!conversation || conversation.frozen || this.messageControl.invalid) return;
    const routeVersion = this.routeVersion;
    const content = this.messageControl.value.trim();
    if (!content) return;
    this.messageService.send(conversation.id, content).subscribe({
      next: message => {
        if (routeVersion !== this.routeVersion || this.selected()?.id !== conversation.id) return;
        this.messages.update(current => [...current, message]);
        this.messageControl.reset();
      },
      error: () => {
        if (routeVersion === this.routeVersion && this.selected()?.id === conversation.id)
          this.error.set('Unable to send message.');
      }
    });
  }

  accept(conversation: Conversation): void {
    const routeVersion = this.routeVersion;
    this.messageService.accept(conversation.id).subscribe({
      next: accepted => {
        if (routeVersion !== this.routeVersion) return;
        this.pending.update(items => items.filter(item => item.id !== conversation.id));
        this.accepted.update(items => [accepted, ...items]);
        this.openConversation(accepted);
      },
      error: () => this.error.set('Unable to accept message request.')
    });
  }

  decline(conversation: Conversation): void {
    const routeVersion = this.routeVersion;
    this.messageService.decline(conversation.id).subscribe({
      next: declined => {
        if (routeVersion !== this.routeVersion) return;
        this.pending.update(items => items.filter(item => item.id !== conversation.id));
        this.declined.update(items => [declined, ...items]);
      },
      error: () => this.error.set('Unable to decline message request.')
    });
  }

  closeConversation(): void {
    const conversation = this.selected();
    if (!conversation) return;
    const routeVersion = this.routeVersion;
    this.messageService.close(conversation.id).subscribe({
      next: closed => {
        if (routeVersion !== this.routeVersion || this.selected()?.id !== conversation.id) return;
        this.selected.set(closed);
        this.accepted.update(items =>
          items.map(item => item.id === closed.id ? closed : item));
      },
      error: () => this.error.set('Unable to close conversation.')
    });
  }
}
