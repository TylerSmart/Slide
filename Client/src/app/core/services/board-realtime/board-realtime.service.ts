import { DestroyRef, Service, inject, signal } from '@angular/core';
import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { BoardEventEnvelope, BoardPresenceUserDto } from '../../models/board.models';
import { AuthService } from '../auth/auth.service';

@Service()
export class BoardRealtimeService {
  private readonly authService = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  private connection: HubConnection | null = null;
  private activeMode: 'board' | 'share' | null = null;
  private activeTargetId: string | null = null;
  private generation = 0;

  readonly presence = signal<readonly BoardPresenceUserDto[]>([]);
  readonly connectionState = signal<'disconnected' | 'connecting' | 'reconnecting' | 'connected'>(
    'disconnected',
  );
  readonly events$ = new Subject<BoardEventEnvelope>();
  readonly reconnected$ = new Subject<void>();
  readonly shareRevoked$ = new Subject<string>();

  private readonly handleWindowOnline = (): void => {
    void this.reconnectActive();
  };

  constructor() {
    if (typeof window !== 'undefined') {
      window.addEventListener('online', this.handleWindowOnline);
    }

    const recoveredSub = this.authService.backendRecovered$?.subscribe?.(() => {
      void this.reconnectActive();
    });

    this.destroyRef.onDestroy(() => {
      recoveredSub?.unsubscribe();
      if (typeof window !== 'undefined') {
        window.removeEventListener('online', this.handleWindowOnline);
      }
      void this.disconnect();
      this.events$.complete();
      this.reconnected$.complete();
      this.shareRevoked$.complete();
    });
  }

  async reconnectActive(): Promise<void> {
    if (!this.activeMode || !this.activeTargetId) {
      return;
    }

    if (
      this.connection &&
      (this.connection.state === HubConnectionState.Connected ||
        this.connection.state === HubConnectionState.Connecting ||
        this.connection.state === HubConnectionState.Reconnecting)
    ) {
      return;
    }

    const mode = this.activeMode;
    const targetId = this.activeTargetId;
    if (mode === 'board') {
      await this.connectBoard(targetId);
    } else {
      await this.connectShare(targetId);
    }
  }

  async connectBoard(boardId: string): Promise<void> {
    if (
      this.activeMode === 'board' &&
      this.activeTargetId === boardId &&
      this.connection &&
      this.connection.state !== HubConnectionState.Disconnected
    ) {
      return;
    }

    await this.disconnect();
    const currentGen = ++this.generation;
    this.activeMode = 'board';
    this.activeTargetId = boardId;
    this.connectionState.set('connecting');

    const conn = new HubConnectionBuilder()
      .withUrl('/hubs/board', {
        accessTokenFactory: () => this.authService.token() ?? '',
      })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('ReceiveBoardEvent', (evt: BoardEventEnvelope) => {
      this.events$.next(evt);
    });

    conn.on('PresenceUpdated', (users: BoardPresenceUserDto[]) => {
      if (this.generation === currentGen) {
        this.presence.set(users ?? []);
      }
    });

    conn.onreconnecting(() => {
      if (this.generation === currentGen) {
        this.connectionState.set('reconnecting');
      }
    });

    conn.onreconnected(async () => {
      if (this.generation === currentGen && this.activeMode === 'board') {
        try {
          const users = await conn.invoke<BoardPresenceUserDto[]>('JoinBoard', boardId);
          this.presence.set(users ?? []);
          this.connectionState.set('connected');
          this.reconnected$.next();
        } catch {
          this.connectionState.set('disconnected');
        }
      }
    });

    conn.onclose(() => {
      if (this.generation === currentGen) {
        this.connectionState.set('disconnected');
      }
    });

    this.connection = conn;

    try {
      await conn.start();
      if (this.generation !== currentGen) {
        await conn.stop();
        return;
      }

      const initialPresence = await conn.invoke<BoardPresenceUserDto[]>('JoinBoard', boardId);
      if (this.generation === currentGen) {
        this.presence.set(initialPresence ?? []);
        this.connectionState.set('connected');
      }
    } catch {
      if (this.generation === currentGen) {
        this.connectionState.set('disconnected');
      }
    }
  }

  async connectShare(shareToken: string): Promise<void> {
    if (
      this.activeMode === 'share' &&
      this.activeTargetId === shareToken &&
      this.connection &&
      this.connection.state !== HubConnectionState.Disconnected
    ) {
      return;
    }

    await this.disconnect();
    const currentGen = ++this.generation;
    this.activeMode = 'share';
    this.activeTargetId = shareToken;
    this.connectionState.set('connecting');

    const conn = new HubConnectionBuilder()
      .withUrl('/hubs/board')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('ReceiveBoardEvent', (evt: BoardEventEnvelope) => {
      this.events$.next(evt);
    });

    conn.on('ShareRevoked', (token: string) => {
      if (this.generation === currentGen) {
        this.shareRevoked$.next(token);
      }
    });

    conn.onreconnecting(() => {
      if (this.generation === currentGen) {
        this.connectionState.set('reconnecting');
      }
    });

    conn.onreconnected(async () => {
      if (this.generation === currentGen && this.activeMode === 'share') {
        try {
          await conn.invoke('JoinShare', shareToken);
          this.connectionState.set('connected');
          this.reconnected$.next();
        } catch {
          this.connectionState.set('disconnected');
        }
      }
    });

    conn.onclose(() => {
      if (this.generation === currentGen) {
        this.connectionState.set('disconnected');
      }
    });

    this.connection = conn;

    try {
      await conn.start();
      if (this.generation !== currentGen) {
        await conn.stop();
        return;
      }

      await conn.invoke('JoinShare', shareToken);
      if (this.generation === currentGen) {
        this.connectionState.set('connected');
      }
    } catch {
      if (this.generation === currentGen) {
        this.connectionState.set('disconnected');
      }
    }
  }

  async disconnect(): Promise<void> {
    this.generation++;
    const conn = this.connection;
    const mode = this.activeMode;
    const target = this.activeTargetId;

    this.connection = null;
    this.activeMode = null;
    this.activeTargetId = null;
    this.presence.set([]);
    this.connectionState.set('disconnected');

    if (!conn) {
      return;
    }

    try {
      if (conn.state === HubConnectionState.Connected && target) {
        if (mode === 'board') {
          await conn.invoke('LeaveBoard', target);
        } else if (mode === 'share') {
          await conn.invoke('LeaveShare', target);
        }
      }
    } catch {
      // Ignore cleanup invoke failures during disconnect
    }

    try {
      await conn.stop();
    } catch {
      // Ignore stop errors
    }
  }
}
