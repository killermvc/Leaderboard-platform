import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { of } from 'rxjs';
import { signal } from '@angular/core';
import { ClerkService } from 'ngx-clerk';

import { UserProfileComponent } from './user-profile';
import { UserService } from '../core/user-service';
import { AuthService } from '../core/auth-service';
import { TranslationService } from '../core/translation.service';
import { FriendshipService } from '../core/friendship-service';

describe('UserProfileComponent', () => {
  let component: UserProfileComponent;
  let fixture: ComponentFixture<UserProfileComponent>;

  beforeEach(async () => {
    const userService = jasmine.createSpyObj<UserService>('UserService', ['getUserProfile']);
    userService.getUserProfile.and.returnValue(of({
      id: 1,
      username: 'Test Player',
      createdAt: new Date().toISOString(),
      totalScoresSubmitted: 0,
      gamesPlayedCount: 0,
      gameRankings: [],
      recentScores: []
    }));

    await TestBed.configureTestingModule({
      imports: [UserProfileComponent],
      providers: [
        { provide: ActivatedRoute, useValue: { params: of({ id: '1' }) } },
        { provide: Router, useValue: { navigate: jasmine.createSpy('navigate'), createUrlTree: () => ({}), serializeUrl: () => '', events: { subscribe: () => ({ unsubscribe: () => {} }) } } },
        { provide: UserService, useValue: userService },
        { provide: AuthService, useValue: { currentUserIdSig: signal<number | null>(1) } },
        { provide: ClerkService, useValue: { user: signal(null) } },
        { provide: TranslationService, useValue: { getLanguage: () => 'en' } },
        { provide: FriendshipService, useValue: jasmine.createSpyObj<FriendshipService>('FriendshipService', ['createRequest']) }
      ]
    })
    .compileComponents();

    fixture = TestBed.createComponent(UserProfileComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
