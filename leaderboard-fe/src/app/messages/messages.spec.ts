import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { convertToParamMap } from '@angular/router';
import { Subject, of } from 'rxjs';

import { MessagesComponent } from './messages';
import { Conversation, Message, MessageService } from '../core/message-service';

describe('MessagesComponent', () => {
  let fixture: ComponentFixture<MessagesComponent>;
  let component: MessagesComponent;
  let routeParams: Subject<ReturnType<typeof convertToParamMap>>;
  let messageService: jasmine.SpyObj<MessageService>;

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
    routeParams = new Subject();
    messageService = jasmine.createSpyObj<MessageService>(
      'MessageService',
      ['getPending', 'getDeclined', 'getAccepted', 'getMessages', 'accept', 'decline', 'close', 'send', 'createRequest']);
    messageService.getPending.and.returnValue(of([]));
    messageService.getDeclined.and.returnValue(of([]));
    messageService.getAccepted.and.returnValue(of([]));
    messageService.getMessages.and.returnValue(of({ messages: [], nextCursor: null }));
    messageService.accept.and.returnValue(of(conversation));
    messageService.decline.and.returnValue(of({ ...conversation, status: 2 }));
    messageService.close.and.returnValue(of({ ...conversation, status: 3 }));
    messageService.send.and.returnValue(of({
      id: 1,
      conversationId: 10,
      senderId: 1,
      content: 'Hello',
      createdAt: new Date().toISOString()
    }));
    messageService.createRequest.and.returnValue(of(conversation));

    await TestBed.configureTestingModule({
      imports: [MessagesComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { paramMap: routeParams.asObservable() }
        },
        {
          provide: MessageService,
          useValue: messageService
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

  it('clears stale selection and history when switching conversations', () => {
    messageService.getAccepted.and.returnValue(of([conversation]));
    routeParams.next(convertToParamMap({ id: '10' }));

    expect(component.selected()?.id).toBe(10);
    expect(component.error()).toBeNull();
    expect(component.messages()).toEqual([]);

    messageService.getAccepted.and.returnValue(of([]));
    routeParams.next(convertToParamMap({ id: '11' }));

    expect(component.selected()).toBeNull();
    expect(component.messages()).toEqual([]);
    expect(component.nextCursor()).toBeNull();
    expect(component.error()).toBe('Conversation unavailable.');
  });

  it('prevents overlapping older-page requests and deduplicates prepended messages', () => {
    const olderRequest = new Subject<{ messages: Message[]; nextCursor: string | null }>();
    messageService.getAccepted.and.returnValue(of([conversation]));
    messageService.getMessages.and.returnValue(olderRequest);

    routeParams.next(convertToParamMap({ id: '10' }));
    component.messages.set([
      { id: 2, conversationId: 10, senderId: 1, content: 'Two', createdAt: new Date().toISOString() }
    ]);

    component.loadOlder(10, 'cursor');
    component.loadOlder(10, 'cursor');
    expect(messageService.getMessages).toHaveBeenCalledTimes(1);

    olderRequest.next({
      messages: [
        { id: 2, conversationId: 10, senderId: 1, content: 'Two', createdAt: new Date().toISOString() },
        { id: 1, conversationId: 10, senderId: 2, content: 'One', createdAt: new Date().toISOString() }
      ],
      nextCursor: null
    });

    expect(component.messages().map(message => message.id)).toEqual([1, 2]);
  });
});
