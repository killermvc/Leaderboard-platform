import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { of, throwError } from 'rxjs';

import { PlayerReportFormComponent } from './player-report-form';
import { PlayerReportService } from '../../core/player-report-service';

describe('PlayerReportFormComponent', () => {
  let fixture: ComponentFixture<PlayerReportFormComponent>;
  let component: PlayerReportFormComponent;
  let reportService: jasmine.SpyObj<PlayerReportService>;

  function setup(queryGameId: string | null, failSubmit = false): void {
    reportService = jasmine.createSpyObj<PlayerReportService>('PlayerReportService', ['submit']);
    if (failSubmit) {
      reportService.submit.and.returnValue(throwError(() => new Error('boom')));
    } else {
      reportService.submit.and.returnValue(of({ id: 7, status: 0, submittedAt: 'now' }));
    }

    TestBed.configureTestingModule({
      imports: [PlayerReportFormComponent],
      providers: [
        { provide: PlayerReportService, useValue: reportService },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ id: '9' }),
              queryParamMap: convertToParamMap(queryGameId === null ? {} : { gameId: queryGameId })
            }
          }
        }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(PlayerReportFormComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  it('requires a category before submitting', () => {
    setup(null);
    component.submit();
    expect(reportService.submit).not.toHaveBeenCalled();
    expect(component.form.invalid).toBeTrue();
  });

  it('bounds the note to 500 characters', () => {
    setup(null);
    component.form.controls.note.setValue('x'.repeat(501));
    expect(component.form.controls.note.invalid).toBeTrue();
    component.form.controls.note.setValue('x'.repeat(500));
    expect(component.form.controls.note.valid).toBeTrue();
  });

  it('submits the parsed game id from the query string', () => {
    setup('3');
    component.form.controls.reason.setValue('0');
    component.submit();
    expect(reportService.submit).toHaveBeenCalledWith(
      jasmine.objectContaining({ targetUserId: 9, gameId: 3 }));
  });

  it('submits null game id when no game context is present', () => {
    setup(null);
    component.form.controls.reason.setValue('0');
    component.submit();
    expect(reportService.submit).toHaveBeenCalledWith(
      jasmine.objectContaining({ targetUserId: 9, gameId: null }));
  });

  it('renders a receipt with role=status on success', () => {
    setup(null);
    component.form.controls.reason.setValue('0');
    component.submit();
    fixture.detectChanges();
    const status = fixture.nativeElement.querySelector('[role="status"]');
    expect(status).toBeTruthy();
    expect(status.textContent).toContain('Receipt #7');
  });

  it('renders an error with role=alert on failure', () => {
    setup(null, true);
    component.form.controls.reason.setValue('0');
    component.submit();
    fixture.detectChanges();
    const alert = fixture.nativeElement.querySelector('[role="alert"]');
    expect(alert).toBeTruthy();
  });
});
