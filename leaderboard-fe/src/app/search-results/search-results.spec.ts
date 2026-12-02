import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { of } from 'rxjs';
import { signal } from '@angular/core';

import { SearchResults } from './search-results';
import { GameService } from '../core/game-service';
import { UserService } from '../core/user-service';
import { AuthService } from '../core/auth-service';
import { ClerkService } from 'ngx-clerk';
import { FriendshipService } from '../core/friendship-service';

describe('SearchResults', () => {
  let component: SearchResults;
  let fixture: ComponentFixture<SearchResults>;

  beforeEach(async () => {
    const gameService = jasmine.createSpyObj<GameService>('GameService', ['getAllGames']);
    gameService.getAllGames.and.returnValue(of([]));
    const userService = jasmine.createSpyObj<UserService>('UserService', ['searchUsers']);
    userService.searchUsers.and.returnValue(of([]));
    const friendshipService = jasmine.createSpyObj<FriendshipService>('FriendshipService', ['createRequest']);

    await TestBed.configureTestingModule({
      imports: [SearchResults],
      providers: [
        { provide: GameService, useValue: gameService },
        { provide: UserService, useValue: userService },
        { provide: ActivatedRoute, useValue: { queryParams: of({}) } },
        { provide: Router, useValue: jasmine.createSpyObj<Router>('Router', ['navigate']) },
        { provide: AuthService, useValue: { currentUserIdSig: signal<number | null>(1) } },
        { provide: ClerkService, useValue: { user: signal(null) } },
        { provide: FriendshipService, useValue: friendshipService }
      ]
    })
    .compileComponents();

    fixture = TestBed.createComponent(SearchResults);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
