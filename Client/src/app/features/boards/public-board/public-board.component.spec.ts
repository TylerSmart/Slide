import { OverlayContainer } from '@angular/cdk/overlay';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, Subject, of } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardEventEnvelope,
  CardDensities,
  CardPriorities,
  ColumnStages,
  PublicBoardDto,
} from '../../../core/models/board.models';
import { BoardRealtimeService } from '../../../core/services/board-realtime/board-realtime.service';
import { BoardSharingService } from '../../../core/services/board-sharing/board-sharing.service';
import { APP_BRAND_ICON, APP_BRAND_MARK_SRC } from '../../../app.branding';
import { ThemeService } from '../../../core/services/theme/theme.service';
import { PublicBoardComponent } from './public-board.component';

describe('PublicBoardComponent', () => {
  let fixture: ComponentFixture<PublicBoardComponent>;
  const paramMap$ = new BehaviorSubject(convertToParamMap({ token: 'tok-pub-1' }));
  const queryParamMap$ = new BehaviorSubject(convertToParamMap({}));
  const events$ = new Subject<BoardEventEnvelope>();
  const shareRevoked$ = new Subject<string>();

  const mockPublicBoard: PublicBoardDto = {
    id: 'b-1',
    title: 'Public Roadmap',
    description: 'Clean read-only view',
    keyPrefix: 'PUB',
    icon: 'view_kanban',
    accentColor: '#2563eb',
    backgroundType: BoardBackgroundTypes.Default,
    backgroundValue: null,
    defaultCardDensity: CardDensities.Comfortable,
    updatedAt: '2026-12-17T00:00:00Z',
    columns: [
      {
        id: 'c-1',
        title: 'Planned',
        position: 'V',
        color: '#2563eb',
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Backlog,
        isCollapsed: false,
      },
    ],
    swimlanes: [],
    labels: [],
    cards: [
      {
        id: 'card-1',
        columnId: 'c-1',
        swimlaneId: null,
        cardNumber: 1,
        cardKey: 'PUB-1',
        title: 'Ship Collaboration',
        descriptionMarkdown: '**Live** roadmap item',
        position: 'V',
        priority: CardPriorities.High,
        startDate: null,
        dueDate: null,
        completedAt: null,
        storyPoints: null,
        coverColor: null,
        coverAttachmentId: null,
        labelIds: [],
        assigneeUsernames: ['alice'],
        checklistItemCount: 0,
        completedChecklistItemCount: 0,
        attachmentCount: 0,
        linkCount: 1,
        isBlocked: true,
        activeBlockerCount: 1,
        createdAt: new Date(Date.now() - 6 * 86_400_000).toISOString(),
        columnEnteredAt: new Date(Date.now() - 4 * 86_400_000).toISOString(),
      },
    ],
  };

  const mockSharing = {
    getPublicBoard: vi.fn().mockReturnValue(of(mockPublicBoard)),
    getPublicCoverThumbnailUrl: vi.fn().mockReturnValue('/api/share/tok-pub-1/thumb'),
  };

  const mockRealtime = {
    connectionState: signal<'disconnected' | 'connecting' | 'reconnecting' | 'connected'>(
      'connected',
    ),
    events$,
    reconnected$: new Subject<void>(),
    shareRevoked$,
    connectShare: vi.fn().mockResolvedValue(undefined),
    disconnect: vi.fn().mockResolvedValue(undefined),
  };

  beforeEach(async () => {
    paramMap$.next(convertToParamMap({ token: 'tok-pub-1' }));
    queryParamMap$.next(convertToParamMap({}));
    mockSharing.getPublicBoard.mockClear();
    mockRealtime.connectShare.mockClear();

    await TestBed.configureTestingModule({
      imports: [PublicBoardComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: paramMap$.asObservable(),
            queryParamMap: queryParamMap$.asObservable(),
            get snapshot() {
              return {
                paramMap: paramMap$.value,
                queryParamMap: queryParamMap$.value,
              };
            },
          },
        },
        { provide: BoardSharingService, useValue: mockSharing },
        { provide: BoardRealtimeService, useValue: mockRealtime },
        {
          provide: ThemeService,
          useValue: { mode: () => 'system', setMode: vi.fn() },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(PublicBoardComponent);
    fixture.detectChanges();
  });

  it('renders public board cards and Blocked badge, and switches to revoked state on ShareRevoked', () => {
    expect(mockSharing.getPublicBoard).toHaveBeenCalledWith('tok-pub-1');
    expect(mockRealtime.connectShare).toHaveBeenCalledWith('tok-pub-1');
    expect(fixture.nativeElement.textContent).toContain('Public Roadmap');
    expect(fixture.nativeElement.querySelector('[data-testid="card-blocked-badge"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="public-card-column-age-chip"]')
        ?.textContent,
    ).toContain('4d');

    shareRevoked$.next('tok-pub-1');
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="public-share-revoked"]'),
    ).toBeTruthy();
  });

  it('hydrates open public card modal from card query parameter and closes on Escape', async () => {
    const overlayContainer = TestBed.inject(OverlayContainer);
    queryParamMap$.next(convertToParamMap({ card: 'PUB-1' }));
    fixture.detectChanges();

    const modal = overlayContainer
      .getContainerElement()
      .querySelector('[data-testid="public-card-modal"]');
    expect(modal).toBeTruthy();
    expect(modal?.textContent).toContain('Ship Collaboration');

    document.body.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Escape', code: 'Escape', keyCode: 27, bubbles: true }),
    );
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, 250));
    fixture.detectChanges();
    expect(
      overlayContainer.getContainerElement().querySelector('[data-testid="public-card-modal"]'),
    ).toBeNull();
  });

  it('renders configured brand mark SVG with CSS mask container or icon fallback', () => {
    if (APP_BRAND_MARK_SRC) {
      const wrap = fixture.nativeElement.querySelector('.brand-icon-wrap.has-svg-mark');
      const brandImg = fixture.nativeElement.querySelector(
        '.brand-icon-wrap img.brand-icon',
      ) as HTMLImageElement | null;
      expect(wrap).toBeTruthy();
      expect(brandImg?.getAttribute('src')).toBe(APP_BRAND_MARK_SRC);
    } else {
      const brandIcon = fixture.nativeElement.querySelector('.brand-icon-wrap mat-icon');
      expect(brandIcon?.textContent?.trim()).toBe(APP_BRAND_ICON);
    }
  });
});
