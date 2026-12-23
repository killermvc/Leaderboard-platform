import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { MessageService } from './message-service';

describe('MessageService', () => {
  let service: MessageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(MessageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('creates a message request and loads accepted conversations', () => {
    service.createRequest(2, 'Hello').subscribe();
    const create = http.expectOne(req => req.url.endsWith('/conversations/requests'));
    expect(create.request.method).toBe('POST');
    create.flush({ id: 10, status: 0 });

    service.getAccepted().subscribe();
    const accepted = http.expectOne(req => req.url.endsWith('/conversations/accepted'));
    expect(accepted.request.method).toBe('GET');
    accepted.flush([]);
  });

  it('sends a message and requests an older-history cursor', () => {
    service.send(10, 'Hello').subscribe();
    const send = http.expectOne(req => req.url.endsWith('/conversations/10/messages'));
    expect(send.request.method).toBe('POST');
    send.flush({ id: 1, conversationId: 10, senderId: 1, content: 'Hello', createdAt: new Date().toISOString() });

    service.getMessages(10, '123|4').subscribe();
    const history = http.expectOne(req =>
      req.url.endsWith('/conversations/10/messages') &&
      req.params.get('before') === '123|4');
    history.flush({ messages: [], nextCursor: null });
  });
});
