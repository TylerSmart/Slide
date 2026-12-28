import { DestroyRef, Service, inject, signal } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import type { BoardDetailDto } from '../../models/board.models';
import type { CreateCardRequest } from '../../models/card.models';
import { AuthService } from '../auth/auth.service';
import { CardService } from '../card/card.service';

export interface OfflineQueuedCreateCard {
  readonly id: string;
  readonly boardId: string;
  readonly request: CreateCardRequest;
  readonly queuedAt: string;
}

const OUTBOX_STORAGE_KEY = 'slide.offline.outbox.v1';
const SNAPSHOT_INDEX_KEY = 'slide.offline.snapshots.index.v1';
const SNAPSHOT_PREFIX = 'slide.offline.board.';
const MAX_CACHED_BOARDS = 5;

function canUseStorage(): boolean {
  return typeof localStorage !== 'undefined';
}

@Service()
export class OfflineOutboxService {
  private readonly cardService = inject(CardService);
  private readonly authService = inject(AuthService);
  private readonly snackBar = inject(MatSnackBar, { optional: true });
  private readonly destroyRef = inject(DestroyRef);

  private readonly pendingItemsState = signal<readonly OfflineQueuedCreateCard[]>(
    this.readOutbox(),
  );
  private flushing = false;

  readonly pendingItems = this.pendingItemsState.asReadonly();
  readonly pendingCount = () => this.pendingItemsState().length;

  private readonly handleWindowOnline = (): void => {
    void this.flush();
  };

  constructor() {
    if (typeof window !== 'undefined') {
      window.addEventListener('online', this.handleWindowOnline);
    }

    const recoveredSub = this.authService.backendRecovered$?.subscribe?.(() => {
      void this.flush();
    });

    this.destroyRef.onDestroy(() => {
      recoveredSub?.unsubscribe();
      if (typeof window !== 'undefined') {
        window.removeEventListener('online', this.handleWindowOnline);
      }
    });
  }

  saveBoardSnapshot(board: BoardDetailDto): void {
    if (!canUseStorage()) {
      return;
    }

    try {
      const payload = JSON.stringify({ savedAt: new Date().toISOString(), board });
      localStorage.setItem(`${SNAPSHOT_PREFIX}${board.id}`, payload);

      const index = this.readSnapshotIndex().filter((id) => id !== board.id);
      index.unshift(board.id);
      while (index.length > MAX_CACHED_BOARDS) {
        const evicted = index.pop();
        if (evicted) {
          localStorage.removeItem(`${SNAPSHOT_PREFIX}${evicted}`);
        }
      }
      localStorage.setItem(SNAPSHOT_INDEX_KEY, JSON.stringify(index));
    } catch {
      // Ignore quota / storage errors
    }
  }

  getBoardSnapshot(boardId: string): { board: BoardDetailDto; savedAt: string } | null {
    if (!canUseStorage()) {
      return null;
    }

    try {
      const raw = localStorage.getItem(`${SNAPSHOT_PREFIX}${boardId}`);
      if (!raw) {
        return null;
      }
      const parsed = JSON.parse(raw) as { savedAt?: string; board?: BoardDetailDto };
      if (!parsed?.board?.id) {
        return null;
      }
      return { board: parsed.board, savedAt: parsed.savedAt ?? '' };
    } catch {
      return null;
    }
  }

  clearSnapshots(): void {
    if (!canUseStorage()) {
      return;
    }
    try {
      for (const id of this.readSnapshotIndex()) {
        localStorage.removeItem(`${SNAPSHOT_PREFIX}${id}`);
      }
      localStorage.removeItem(SNAPSHOT_INDEX_KEY);
    } catch {
      // Ignore storage errors
    }
  }

  enqueueCreateCard(boardId: string, request: CreateCardRequest): OfflineQueuedCreateCard {
    const item: OfflineQueuedCreateCard = {
      id:
        typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
          ? crypto.randomUUID()
          : `outbox-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
      boardId,
      request,
      queuedAt: new Date().toISOString(),
    };
    const next = [...this.pendingItemsState(), item];
    this.pendingItemsState.set(next);
    this.writeOutbox(next);
    return item;
  }

  async flush(): Promise<number> {
    if (this.flushing || !this.authService.token()) {
      return 0;
    }

    const queue = [...this.pendingItemsState()];
    if (queue.length === 0) {
      return 0;
    }

    this.flushing = true;
    let syncedCount = 0;
    const remaining: OfflineQueuedCreateCard[] = [];

    try {
      for (const item of queue) {
        try {
          await firstValueFrom(this.cardService.createCard(item.boardId, item.request));
          syncedCount++;
        } catch (err: unknown) {
          const status = (err as { status?: number } | null)?.status;
          if (status === 0 || status === undefined || status >= 500) {
            remaining.push(item);
          }
        }
      }

      this.pendingItemsState.set(remaining);
      this.writeOutbox(remaining);

      if (syncedCount > 0) {
        this.snackBar?.open(
          `Synced ${syncedCount} offline ${syncedCount === 1 ? 'card' : 'cards'}.`,
          'Close',
          { duration: 3500 },
        );
      }

      return syncedCount;
    } finally {
      this.flushing = false;
    }
  }

  private readOutbox(): readonly OfflineQueuedCreateCard[] {
    if (!canUseStorage()) {
      return [];
    }
    try {
      const raw = localStorage.getItem(OUTBOX_STORAGE_KEY);
      if (!raw) {
        return [];
      }
      const parsed = JSON.parse(raw);
      return Array.isArray(parsed) ? (parsed as OfflineQueuedCreateCard[]) : [];
    } catch {
      return [];
    }
  }

  private writeOutbox(items: readonly OfflineQueuedCreateCard[]): void {
    if (!canUseStorage()) {
      return;
    }
    try {
      if (items.length === 0) {
        localStorage.removeItem(OUTBOX_STORAGE_KEY);
      } else {
        localStorage.setItem(OUTBOX_STORAGE_KEY, JSON.stringify(items));
      }
    } catch {
      // Ignore storage errors
    }
  }

  private readSnapshotIndex(): string[] {
    try {
      const raw = localStorage.getItem(SNAPSHOT_INDEX_KEY);
      const parsed = raw ? JSON.parse(raw) : [];
      return Array.isArray(parsed) ? (parsed as string[]) : [];
    } catch {
      return [];
    }
  }
}
