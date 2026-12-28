import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { MyReportsComponent } from './my-reports';
import { PlayerReportService, PlayerReportReporter } from '../../core/player-report-service';

describe('MyReportsComponent', () => {
  let fixture: ComponentFixture<MyReportsComponent>;
  let component: MyReportsComponent;
  let reportService: jasmine.SpyObj<PlayerReportService>;

  const newReport: PlayerReportReporter = {
    id: 1, targetUserId: 9, reason: 0, status: 0, submittedAt: 'now'
  };

  function setup(reports: PlayerReportReporter[] | 'error'): void {
    reportService = jasmine.createSpyObj<PlayerReportService>(
      'PlayerReportService', ['getMine', 'updateNote', 'withdraw']);
    reportService.getMine.and.returnValue(
      reports === 'error' ? throwError(() => new Error('boom')) : of(reports));
    reportService.updateNote.and.returnValue(of(newReport));
    reportService.withdraw.and.returnValue(of({ message: 'ok' }));

    TestBed.configureTestingModule({
      imports: [MyReportsComponent],
      providers: [{ provide: PlayerReportService, useValue: reportService }]
    }).compileComponents();

    fixture = TestBed.createComponent(MyReportsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  it('shows an empty state when there are no reports', () => {
    setup([]);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('You have no reports.');
  });

  it('renders one report as one item', () => {
    setup([newReport]);
    fixture.detectChanges();
    const articles = fixture.nativeElement.querySelectorAll('article');
    expect(articles.length).toBe(1);
    expect(fixture.nativeElement.textContent).toContain('Report #1');
  });

  it('shows an error state when loading fails', () => {
    setup('error');
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]')).toBeTruthy();
  });

  it('offers withdraw only for a New report', () => {
    setup([newReport]);
    fixture.detectChanges();
    const buttons = Array.from(
      fixture.nativeElement.querySelectorAll('button')) as HTMLButtonElement[];
    expect(buttons.some(button => button.textContent?.includes('Withdraw report'))).toBeTrue();
  });

  it('does not offer note updates or withdrawal for an in-review report', () => {
    setup([{ ...newReport, status: 1 }]);
    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('In review');
    expect(text).not.toContain('Update note');
    expect(text).not.toContain('Withdraw report');
  });

  it('renders the closed state without update or withdrawal actions', () => {
    setup([{ ...newReport, status: 2, closedAt: 'closed' }]);
    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Closed');
    expect(text).not.toContain('Update note');
    expect(text).not.toContain('Withdraw report');
  });

  it('updates a note through the service', () => {
    setup([newReport]);
    component.notes[newReport.id] = 'updated';
    component.save(newReport);
    expect(reportService.updateNote).toHaveBeenCalledWith(1, 'updated');
  });
});
