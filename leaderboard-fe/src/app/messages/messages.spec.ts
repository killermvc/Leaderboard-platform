import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { convertToParamMap } from '@angular/router';
import { of } from 'rxjs';

import { MessagesComponent } from './messages';
import { Conversation, MessageService } from '../core/message-service';

describe('MessagesComponent', () => {
  let fixture: ComponentFixture<MessagesComponent>;
  let component: MessagesComponent;

  const conversation: Conversation = {
    id: 10,
    counterpartUserId: 2,
    counterpartUsername: 'Player Two',
    status: 1,
    openingMessage: 'Hello',
    createdAt: new Date().toISOString(),
    acceptedAt: new Date().toISOString(),
    declinedAt: null,
    closedAt: null,
    lastMessageAt: null,
    isRequester: false,
    frozen: false,
    availability: 'Available',
    pausedNotice: null
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MessagesComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { paramMap: of(convertToParamMap({})) }
        },
        {
          provide: MessageService,
          useValue: {
            getPending: () => of([]),
            getDeclined: () => of([]),
            getAccepted: () => of([]),
            getMessages: () => of({ messages: [], nextCursor: null }),
            accept: () => of(conversation),
            decline: () => of({ ...conversation, status: 2 }),
            close: () => of({ ...conversation, status: 3 }),
            send: () => of({
              id: 1,
              conversationId: 10,
              senderId: 1,
              content: 'Hello',
              createdAt: new Date().toISOString()
            })
          }
        }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MessagesComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('renders empty states for requests and conversations', () => {
    expect(component.pending()).toEqual([]);
    expect(component.declined()).toEqual([]);
    expect(component.accepted()).toEqual([]);
    expect(component.isEmpty()).toBeTrue();
  });

  it('shows unavailable messaging when a conversation is frozen', () => {
    component.selected.set({ ...conversation, frozen: true });
    component.view.set('accepted');
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Messaging is unavailable');
  });
});
