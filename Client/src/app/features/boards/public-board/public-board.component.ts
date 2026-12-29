import { DatePipe } from '@angular/common';
import { DestroyRef, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTabsModule } from '@angular/material/tabs';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, ParamMap, Router, RouterLink, convertToParamMap } from '@angular/router';
import { EMPTY, debounceTime } from 'rxjs';
import { APP_BRAND_ICON, APP_BRAND_MARK_SRC, APP_NAME } from '../../../app.branding';
import { apiErrorMessage } from '../../../core/api/api-error';
import { isIsoDateOverdue } from '../../../core/api/iso-date';
import { compareOrdinal } from '../../../core/utils/ordinal';
import {
  navigateWithQueryParams,
  paramMapToRecord,
  serializeQueryParams,
} from '../../../core/utils/url-query-sync';
import {
  BoardBackgroundTypes,
  CardDensities,
  CardPriorities,
  CardPriority,
  ColumnStages,
  PublicBoardDto,
  PublicCardSummaryDto,
  PublicColumnDto,
  PublicLabelDto,
} from '../../../core/models/board.models';
import { BoardRealtimeService } from '../../../core/services/board-realtime/board-realtime.service';
import { BoardSharingService } from '../../../core/services/board-sharing/board-sharing.service';
import { ThemeService } from '../../../core/services/theme/theme.service';
import {
  ColumnAgeSeverity,
  formatColumnAgeShort,
  formatColumnAgeTooltip,
  getColumnAgeSeverity,
  hasColumnAge,
} from '../../../core/utils/column-age';
import {
  PublicCardDialogComponent,
  PublicCardDialogData,
} from '../public-card-dialog/public-card-dialog.component';

const PRIORITY_LABELS: Record<CardPriority, string> = {
  0: 'None',
  1: 'Low',
  2: 'Medium',
  3: 'High',
  4: 'Urgent',
};

const PRIORITY_COLORS: Record<CardPriority, string> = {
  0: '#94a3b8',
  1: '#0ea5e9',
  2: '#d97706',
  3: '#ea580c',
  4: '#dc2626',
};

@Component({
  selector: 'app-public-board',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatTabsModule,
    MatToolbarModule,
    MatTooltipModule,
  ],
  templateUrl: './public-board.component.html',
  styleUrl: './public-board.component.scss',
})
export class PublicBoardComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly sharingService = inject(BoardSharingService);
  private readonly realtimeService = inject(BoardRealtimeService);
  private readonly themeService = inject(ThemeService);
  private readonly dialog = inject(MatDialog);
  private readonly destroyRef = inject(DestroyRef);

  private readonly paramMap = toSignal(this.route.paramMap, {
    initialValue: this.route.snapshot?.paramMap ?? convertToParamMap({}),
  });
  private readonly queryParamMap = toSignal(this.route.queryParamMap ?? EMPTY, {
    initialValue: this.route.snapshot?.queryParamMap ?? convertToParamMap({}),
  });
  private activeToken: string | null = null;
  private isHydratingFromRoute = false;
  private pendingQuerySignature: string | null = null;
  private prevSelectedCardKey: string | null = null;
  private cardDialogRef: MatDialogRef<PublicCardDialogComponent> | null = null;
  private openedCardId: string | null = null;

  protected readonly brandName = APP_NAME;
  protected readonly brandIcon = APP_BRAND_ICON;
  protected readonly brandMarkSrc = APP_BRAND_MARK_SRC;
  protected readonly cardDensityConstants = CardDensities;
  protected readonly cardPriorityConstants = CardPriorities;

  protected readonly loading = signal(true);
  protected readonly revokedOrUnavailable = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly board = signal<PublicBoardDto | null>(null);
  protected readonly selectedCard = signal<PublicCardSummaryDto | null>(null);
  protected readonly selectedCardKey = signal<string | null>(null);
  protected readonly mobileActiveColumnId = signal<string | null>(null);
  protected readonly realtimeConnectionState = this.realtimeService.connectionState;

  protected readonly themeIcon = computed(() => {
    const mode = this.themeService.mode();
    if (mode === 'light') {
      return 'light_mode';
    }
    if (mode === 'dark') {
      return 'dark_mode';
    }
    return 'contrast';
  });

  protected readonly backgroundClass = computed(() => {
    switch (this.board()?.backgroundType) {
      case BoardBackgroundTypes.Tint:
        return 'tint';
      case BoardBackgroundTypes.Dots:
        return 'dots';
      case BoardBackgroundTypes.Grid:
        return 'grid';
      case BoardBackgroundTypes.CoverImage:
        return 'cover';
      default:
        return 'default';
    }
  });

  protected readonly coverImageStyle = computed(() => {
    const current = this.board();
    if (current?.backgroundType === BoardBackgroundTypes.CoverImage && current.backgroundValue) {
      return `url("${current.backgroundValue}")`;
    }
    return null;
  });

  protected readonly orderedColumns = computed(() =>
    [...(this.board()?.columns ?? [])].sort((a, b) => compareOrdinal(a.position, b.position)),
  );

  protected readonly activeMobileColumn = computed(() => {
    const cols = this.orderedColumns();
    if (cols.length === 0) {
      return null;
    }
    const selectedId = this.mobileActiveColumnId();
    return cols.find((c) => c.id === selectedId) ?? cols[0];
  });

  private readonly labelLookup = computed(() => {
    const map = new Map<string, PublicLabelDto>();
    for (const lbl of this.board()?.labels ?? []) {
      map.set(lbl.id, lbl);
    }
    return map;
  });

  constructor() {
    this.hydrateQueryParams(this.route.snapshot?.queryParamMap);
    this.prevSelectedCardKey = this.selectedCardKey();

    effect(() => {
      const token = this.paramMap()?.get('token') ?? null;
      const qMap = this.queryParamMap();

      untracked(() => {
        if (token && token !== this.activeToken) {
          this.pendingQuerySignature = null;
          this.hydrateQueryParams(qMap);
          this.prevSelectedCardKey = this.selectedCardKey();
          this.activeToken = token;
          this.loadPublicBoard(token, true);
          void this.realtimeService.connectShare(token);
          return;
        }

        if (token && qMap) {
          const incomingSig = serializeQueryParams(paramMapToRecord(qMap));
          if (this.pendingQuerySignature !== null) {
            if (incomingSig === this.pendingQuerySignature) {
              this.pendingQuerySignature = null;
            }
          } else if (incomingSig !== serializeQueryParams(this.buildUrlQueryParams())) {
            this.hydrateQueryParams(qMap);
            this.prevSelectedCardKey = this.selectedCardKey();
            const currentBoard = this.board();
            const key = this.selectedCardKey();
            if (currentBoard) {
              this.selectedCard.set(
                key
                  ? (currentBoard.cards.find(
                      (c) => c.cardKey.toLowerCase() === key.toLowerCase(),
                    ) ?? null)
                  : null,
              );
            } else if (!key) {
              this.selectedCard.set(null);
            }
          }
        }
      });
    });

    effect(() => {
      if (!this.activeToken || this.isHydratingFromRoute) {
        return;
      }
      const nextParams = this.buildUrlQueryParams();
      const nextCardKey = this.selectedCardKey();
      const nextSig = serializeQueryParams(nextParams);
      const currentSig = serializeQueryParams(
        paramMapToRecord(untracked(() => this.queryParamMap())),
      );
      if (nextSig === currentSig || nextSig === this.pendingQuerySignature) {
        this.prevSelectedCardKey = nextCardKey;
        return;
      }

      const pushHistory = nextCardKey !== this.prevSelectedCardKey;
      this.prevSelectedCardKey = nextCardKey;
      this.pendingQuerySignature = nextSig;
      void navigateWithQueryParams(this.router, this.route, nextParams, !pushHistory).then(() => {
        if (this.pendingQuerySignature === nextSig) {
          this.pendingQuerySignature = null;
        }
      });
    });

    effect(() => {
      const card = this.selectedCard();
      untracked(() => this.syncCardDialog(card));
    });

    this.realtimeService.events$
      .pipe(debounceTime(180), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.activeToken && !this.revokedOrUnavailable()) {
          this.loadPublicBoard(this.activeToken, false);
        }
      });

    this.realtimeService.reconnected$?.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      if (this.activeToken && !this.revokedOrUnavailable()) {
        this.loadPublicBoard(this.activeToken, false);
      }
    });

    this.realtimeService.shareRevoked$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((revokedToken) => {
        if (this.activeToken && revokedToken === this.activeToken) {
          this.revokedOrUnavailable.set(true);
          this.board.set(null);
          this.selectedCard.set(null);
          this.errorMessage.set('This public share link has been revoked.');
        }
      });

    this.destroyRef.onDestroy(() => {
      this.cardDialogRef?.close();
      this.cardDialogRef = null;
      this.openedCardId = null;
      void this.realtimeService.disconnect();
    });
  }

  protected cycleThemeMode(): void {
    const current = this.themeService.mode();
    const next = current === 'system' ? 'light' : current === 'light' ? 'dark' : 'system';
    this.themeService.setMode(next);
  }

  protected columnCards(columnId: string): readonly PublicCardSummaryDto[] {
    return (this.board()?.cards ?? [])
      .filter((c) => c.columnId === columnId)
      .sort((a, b) => compareOrdinal(a.position, b.position));
  }

  protected cardLabels(card: PublicCardSummaryDto): PublicLabelDto[] {
    const idSet = new Set(card.labelIds);
    return (this.board()?.labels ?? []).filter((l) => idSet.has(l.id));
  }

  protected coverThumbnailUrl(cardId: string, attachmentId: string): string {
    return this.sharingService.getPublicCoverThumbnailUrl(
      this.activeToken ?? '',
      cardId,
      attachmentId,
    );
  }

  protected isCardOverdue(card: PublicCardSummaryDto, col: PublicColumnDto): boolean {
    if (!card.dueDate || col.stage === ColumnStages.Done) {
      return false;
    }
    return isIsoDateOverdue(card.dueDate);
  }

  protected cardHasColumnAge(card: PublicCardSummaryDto): boolean {
    return hasColumnAge(card);
  }

  protected cardColumnAgeShort(card: PublicCardSummaryDto): string {
    return formatColumnAgeShort(card);
  }

  protected cardColumnAgeTooltip(card: PublicCardSummaryDto, col: PublicColumnDto): string {
    return formatColumnAgeTooltip(card, col.title);
  }

  protected cardColumnAgeSeverity(
    card: PublicCardSummaryDto,
    col: PublicColumnDto,
  ): ColumnAgeSeverity {
    return getColumnAgeSeverity(card, col.stage);
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_LABELS[priority];
  }

  protected priorityColor(priority: CardPriority): string {
    return PRIORITY_COLORS[priority];
  }

  protected openCard(card: PublicCardSummaryDto): void {
    this.selectedCardKey.set(card.cardKey);
    this.selectedCard.set(card);
  }

  protected closeCard(): void {
    this.selectedCardKey.set(null);
    this.selectedCard.set(null);
  }

  private syncCardDialog(card: PublicCardSummaryDto | null): void {
    if (!card) {
      if (this.cardDialogRef) {
        const ref = this.cardDialogRef;
        this.cardDialogRef = null;
        this.openedCardId = null;
        ref.close();
      }
      return;
    }

    const data: PublicCardDialogData = {
      card,
      coverUrl: card.coverAttachmentId
        ? this.coverThumbnailUrl(card.id, card.coverAttachmentId)
        : null,
    };

    if (this.cardDialogRef && this.openedCardId === card.id) {
      this.cardDialogRef.componentInstance?.updateData(data);
      return;
    }

    if (this.cardDialogRef) {
      const prev = this.cardDialogRef;
      this.cardDialogRef = null;
      this.openedCardId = null;
      prev.close();
    }

    const ref = this.dialog.open(PublicCardDialogComponent, {
      data,
      width: 'min(560px, 94vw)',
      maxWidth: '94vw',
      maxHeight: '85dvh',
      panelClass: 'public-card-dialog-panel',
    });
    this.cardDialogRef = ref;
    this.openedCardId = card.id;

    ref
      .afterClosed()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.cardDialogRef === ref) {
          this.cardDialogRef = null;
          this.openedCardId = null;
          this.closeCard();
        }
      });
  }

  private loadPublicBoard(token: string, showLoadingSpinner = true): void {
    if (showLoadingSpinner) {
      this.loading.set(true);
    }
    this.errorMessage.set(null);

    this.sharingService.getPublicBoard(token).subscribe({
      next: (dto) => {
        this.revokedOrUnavailable.set(false);
        this.board.set(dto);
        if (
          dto.columns.length > 0 &&
          (!this.mobileActiveColumnId() ||
            !dto.columns.some((c) => c.id === this.mobileActiveColumnId()))
        ) {
          this.mobileActiveColumnId.set(this.orderedColumns()[0]?.id ?? dto.columns[0].id);
        }
        const hydratedKey = this.selectedCardKey();
        if (hydratedKey) {
          const matchedCard =
            dto.cards.find((c) => c.cardKey.toLowerCase() === hydratedKey.toLowerCase()) ?? null;
          this.selectedCard.set(matchedCard);
          if (!matchedCard) {
            this.selectedCardKey.set(null);
          }
        } else {
          const open = this.selectedCard();
          if (open) {
            const freshCard = dto.cards.find((c) => c.id === open.id) ?? null;
            this.selectedCard.set(freshCard);
          }
        }
        this.loading.set(false);
      },
      error: (err) => {
        this.loading.set(false);
        this.revokedOrUnavailable.set(true);
        this.board.set(null);
        this.selectedCard.set(null);
        this.errorMessage.set(
          apiErrorMessage(err, 'This public share link is invalid, expired, or has been revoked.'),
        );
      },
    });
  }

  private hydrateQueryParams(qMap: ParamMap | null | undefined): void {
    this.isHydratingFromRoute = true;
    try {
      this.selectedCardKey.set(qMap?.get('card')?.trim() || null);
      this.mobileActiveColumnId.set(qMap?.get('col') || null);
    } finally {
      this.isHydratingFromRoute = false;
    }
  }

  private buildUrlQueryParams(): Record<string, string> {
    const params: Record<string, string> = {};
    const cardKey = this.selectedCardKey();
    if (cardKey) {
      params['card'] = cardKey;
    }
    const mobileColId = this.mobileActiveColumnId();
    const currentBoard = this.board();
    if (currentBoard) {
      const cols = this.orderedColumns();
      const firstColId = cols[0]?.id ?? null;
      if (mobileColId && mobileColId !== firstColId && cols.some((c) => c.id === mobileColId)) {
        params['col'] = mobileColId;
      }
    } else if (mobileColId) {
      params['col'] = mobileColId;
    }
    return params;
  }
}
