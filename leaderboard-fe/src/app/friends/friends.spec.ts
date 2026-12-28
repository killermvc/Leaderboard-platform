import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { of } from 'rxjs';
import { signal } from '@angular/core';

import { FriendsComponent } from './friends';
import { FriendshipService } from '../core/friendship-service';
import { AuthService } from '../core/auth-service';

describe('FriendsComponent', () => {
  let component: FriendsComponent;
  let fixture: ComponentFixture<FriendsComponent>;

  beforeEach(async () => {
    const friendshipService = jasmine.createSpyObj<FriendshipService>('FriendshipService', [
      'getIncoming', 'getSent', 'getFriends', 'removeFriend',
    ]);
    friendshipService.getIncoming.and.returnValue(of([]));
    friendshipService.getSent.and.returnValue(of([]));
    friendshipService.getFriends.and.returnValue(of([]));
    friendshipService.removeFriend.and.returnValue(of({ removed: true }));

    await TestBed.configureTestingModule({
      imports: [FriendsComponent],
      providers: [
        { provide: FriendshipService, useValue: friendshipService },
        { provide: AuthService, useValue: { currentUserIdSig: signal<number | null>(1) } },
        { provide: Router, useValue: { navigate: jasmine.createSpy('navigate'), createUrlTree: () => ({}), serializeUrl: () => '', events: { subscribe: () => ({ unsubscribe: () => {} }) } } },
        { provide: ActivatedRoute, useValue: { params: of({}), queryParams: of({}) } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(FriendsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
