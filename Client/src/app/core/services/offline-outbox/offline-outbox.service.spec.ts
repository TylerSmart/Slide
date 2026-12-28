import { TestBed } from '@angular/core/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Subject, of, throwError } from 'rxjs';
import type { BoardDetailDto } from '../../models/board.models';
import { AuthService } from '../auth/auth.service';
import { CardService } from '../card/card.service';
import { OfflineOutboxService } from './offline-outbox.service';

describe('OfflineOutboxService', () => {
  let service: OfflineOutboxService;
  const backendRecovered$ = new Subject<boolean>();
  const mockCardService = {
    createCard: vi.fn(),
  };
  const mockSnackBar = {
    open: vi.fn(),
  };

  beforeEach(() => {
    localStorage.clear();
    mockCardService.createCard.mockReset();
    mockSnackBar.open.mockReset();

    TestBed.configureTestingModule({
      providers: [
        OfflineOutboxService,
        { provide: CardService, useValue: mockCardService },
        {
          provide: AuthService,
          useValue: {
            token: () => 'jwt-token',
            backendRecovered$,
          },
        },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    });
    service = TestBed.inject(OfflineOutboxService);
  });

  afterEach(() => {
    localStorage.clear();
  });

  it('caches and retrieves board snapshots up to 5 boards', () => {
    for (let i = 1; i <= 6; i++) {
      service.saveBoardSnapshot({ id: `b-${i}`, title: `Board ${i}` } as BoardDetailDto);
    }

    expect(service.getBoardSnapshot('b-1')).toBeNull();
    expect(service.getBoardSnapshot('b-6')?.board.title).toBe('Board 6');
  });

  it('queues offline card creations and flushes on reconnect', async () => {
    service.enqueueCreateCard('b-1', { columnId: 'c-1', title: 'Offline task' });
    service.enqueueCreateCard('b-1', { columnId: 'c-1', title: 'Still offline' });
    expect(service.pendingCount()).toBe(2);

    mockCardService.createCard
      .mockReturnValueOnce(of({ id: 'card-1' }))
      .mockReturnValueOnce(throwError(() => ({ status: 0 })));

    const synced = await service.flush();
    expect(synced).toBe(1);
    expect(service.pendingCount()).toBe(1);
    expect(mockSnackBar.open).toHaveBeenCalled();

    mockCardService.createCard.mockReturnValueOnce(of({ id: 'card-2' }));
    const syncedSecond = await service.flush();
    expect(syncedSecond).toBe(1);
    expect(service.pendingCount()).toBe(0);
  });
});
