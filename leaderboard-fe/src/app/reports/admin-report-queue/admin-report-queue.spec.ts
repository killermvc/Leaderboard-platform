import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { AdminReportQueueComponent } from './admin-report-queue';
import {
  PlayerReportQueueItem,
  PlayerReportReviewer,
  PlayerReportService
} from '../../core/player-report-service';

describe('AdminReportQueueComponent', () => {
  let fixture: ComponentFixture<AdminReportQueueComponent>;
  let component: AdminReportQueueComponent;
  let reportService: jasmine.SpyObj<PlayerReportService>;

  const queueItem: PlayerReportQueueItem = {
    id: 1, targetUserId: 9, reason: 2, note: 'threat', status: 0, submittedAt: 'now'
  };
  const detail: PlayerReportReviewer = {
    id: 1, reporterUserId: 4, targetUserId: 9, reason: 2, note: 'threat',
    status: 1, submittedAt: 'now'
  };

  function setup(items: PlayerReportQueueItem[]): void {
    reportService = jasmine.createSpyObj<PlayerReportService>(
      'PlayerReportService', ['getAdminQueue', 'getAdminDetail', 'beginReview', 'closeReport']);
    reportService.getAdminQueue.and.returnValue(of(items));
    reportService.getAdminDetail.and.returnValue(of(detail));
    reportService.beginReview.and.returnValue(of(detail));
    reportService.closeReport.and.returnValue(of(detail));

    TestBed.configureTestingModule({
      imports: [AdminReportQueueComponent],
      providers: [{ provide: PlayerReportService, useValue: reportService }]
    }).compileComponents();

    fixture = TestBed.createComponent(AdminReportQueueComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  it('shows an empty state when there are no reports', () => {
    setup([]);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('No reports are available.');
  });

  it('renders queue detail fields without reporter identity in the list', () => {
    setup([queueItem]);
    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Reason: Threats');
    expect(text).toContain('Reporter note: threat');
    expect(text).not.toContain('Reporter user ID:');
  });

  it('requests the queue with pagination parameters', () => {
    const fullPage = Array.from({ length: 20 }, (_, index) => ({
      ...queueItem, id: index + 1
    }));
    setup(fullPage);
    expect(reportService.getAdminQueue).toHaveBeenCalledWith(20, 0);
    component.nextPage();
    expect(reportService.getAdminQueue).toHaveBeenCalledWith(20, 20);
  });

  it('loads guarded detail when requested', () => {
    setup([queueItem]);
    component.showDetail(queueItem);
    expect(reportService.getAdminDetail).toHaveBeenCalledWith(1);
    expect(component.detail()).toEqual(detail);
  });

  it('begins review through the service', () => {
    setup([queueItem]);
    component.beginReview(queueItem);
    expect(reportService.beginReview).toHaveBeenCalledWith(1);
  });

  it('requires an internal note before closing', () => {
    setup([queueItem]);
    component.closeReport(queueItem);
    expect(reportService.closeReport).not.toHaveBeenCalled();
    expect(component.error()).toContain('internal close note');
  });
});
