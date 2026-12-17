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
  readonly connectionState = signal<'disconnected' | 'connecting' | 'connected'>('disconnected');
  readonly events$ = new Subject<BoardEventEnvelope>();
  readonly shareRevoked$ = new Subject<string>();

  constructor() {
    this.destroyRef.onDestroy(() => {
      void this.disconnect();
      this.events$.complete();
      this.shareRevoked$.complete();
    });
  }

  async connectBoard(boardId: string): Promise<void> {
    if (this.activeMode === 'board' && this.activeTargetId === boardId && this.connection) {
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

    conn.onreconnected(async () => {
      if (this.generation === currentGen && this.activeMode === 'board') {
        try {
          const users = await conn.invoke<BoardPresenceUserDto[]>('JoinBoard', boardId);
          this.presence.set(users ?? []);
          this.connectionState.set('connected');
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
    if (this.activeMode === 'share' && this.activeTargetId === shareToken && this.connection) {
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

    conn.onreconnected(async () => {
      if (this.generation === currentGen && this.activeMode === 'share') {
        try {
          await conn.invoke('JoinShare', shareToken);
          this.connectionState.set('connected');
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
