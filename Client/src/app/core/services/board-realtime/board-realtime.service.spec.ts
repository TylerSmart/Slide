import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { BoardRealtimeService } from './board-realtime.service';

describe('BoardRealtimeService', () => {
  let service: BoardRealtimeService;
  const backendRecovered$ = new Subject<boolean>();

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        BoardRealtimeService,
        {
          provide: AuthService,
          useValue: {
            token: () => 'jwt-token',
            backendRecovered$,
          },
        },
      ],
    });
    service = TestBed.inject(BoardRealtimeService);
  });

  it('starts disconnected with empty presence', () => {
    expect(service.connectionState()).toBe('disconnected');
    expect(service.presence()).toEqual([]);
  });

  it('disconnect resets state cleanly even when no connection exists', async () => {
    await service.disconnect();
    expect(service.connectionState()).toBe('disconnected');
    expect(service.presence()).toEqual([]);
  });

  it('exposes reconnected$ and ignores reconnectActive when idle', async () => {
    let reconnected = 0;
    service.reconnected$.subscribe(() => {
      reconnected++;
    });
    await service.reconnectActive();
    expect(reconnected).toBe(0);
    expect(service.connectionState()).toBe('disconnected');
  });
});
