import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { PlayerReportService, PLAYER_REPORT_ROUTE } from './player-report-service';
import { environment } from '../../environments/environment';

describe('PlayerReportService', () => {
  let service: PlayerReportService;
  let httpMock: HttpTestingController;
  const baseUrl = `${environment.apiUrl.replace(/\/auth$/, '')}/${PLAYER_REPORT_ROUTE}`;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule],
      providers: [PlayerReportService]
    });
    service = TestBed.inject(PlayerReportService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('composes the api/player-safety/reports base path', () => {
    expect(baseUrl).toContain('/api/player-safety/reports');
    expect(PLAYER_REPORT_ROUTE).toBe('player-safety/reports');
  });

  it('submits a report to the base endpoint', () => {
    service.submit({ targetUserId: 9, reason: 0, note: 'hi', gameId: 3 }).subscribe();
    const req = httpMock.expectOne(baseUrl);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ targetUserId: 9, reason: 0, note: 'hi', gameId: 3 });
    req.flush({ id: 1, status: 0, submittedAt: 'now' });
  });

  it('loads the reporter list from /mine', () => {
    service.getMine().subscribe();
    const req = httpMock.expectOne(`${baseUrl}/mine`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('updates a note through /{id}/note', () => {
    service.updateNote(12, 'updated').subscribe();
    const req = httpMock.expectOne(`${baseUrl}/12/note`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ note: 'updated' });
    req.flush({});
  });

  it('withdraws through /{id}/withdraw', () => {
    service.withdraw(12).subscribe();
    const req = httpMock.expectOne(`${baseUrl}/12/withdraw`);
    expect(req.request.method).toBe('POST');
    req.flush({ message: 'ok' });
  });

  it('requests the admin queue with pagination parameters', () => {
    service.getAdminQueue(20, 40).subscribe();
    const req = httpMock.expectOne(`${baseUrl}/admin/queue?limit=20&offset=40`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('loads admin detail from /admin/{id}', () => {
    service.getAdminDetail(12).subscribe();
    const req = httpMock.expectOne(`${baseUrl}/admin/12`);
    expect(req.request.method).toBe('GET');
    req.flush({});
  });

  it('begins review and closes through the admin endpoints', () => {
    service.beginReview(12).subscribe();
    const begin = httpMock.expectOne(`${baseUrl}/admin/12/begin-review`);
    expect(begin.request.method).toBe('POST');
    begin.flush({});

    service.closeReport(12, 1, 'handled').subscribe();
    const close = httpMock.expectOne(`${baseUrl}/admin/12/close`);
    expect(close.request.method).toBe('POST');
    expect(close.request.body).toEqual({ resolution: 1, internalNote: 'handled' });
    close.flush({});
  });
});
