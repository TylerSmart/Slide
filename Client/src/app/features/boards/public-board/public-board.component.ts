import { DatePipe } from '@angular/common';
import { DestroyRef, Component, computed, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTabsModule } from '@angular/material/tabs';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { debounceTime } from 'rxjs';
import { APP_BRAND_ICON, APP_NAME } from '../../../app.branding';
import { apiErrorMessage } from '../../../core/api/api-error';
import { compareOrdinal } from '../../../core/utils/ordinal';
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
import { renderMarkdownPreview } from '../../../core/utils/markdown-preview';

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
    MatTooltipModule,
  ],
  templateUrl: './public-board.component.html',
  styleUrl: './public-board.component.scss',
})
export class PublicBoardComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly sharingService = inject(BoardSharingService);
  private readonly realtimeService = inject(BoardRealtimeService);
  private readonly themeService = inject(ThemeService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly paramMap = toSignal(this.route.paramMap);
  private activeToken: string | null = null;

  protected readonly brandName = APP_NAME;
  protected readonly brandIcon = APP_BRAND_ICON;
  protected readonly cardDensityConstants = CardDensities;
  protected readonly cardPriorityConstants = CardPriorities;

  protected readonly loading = signal(true);
  protected readonly revokedOrUnavailable = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly board = signal<PublicBoardDto | null>(null);
  protected readonly selectedCard = signal<PublicCardSummaryDto | null>(null);
  protected readonly mobileActiveColumnId = signal<string | null>(null);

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
    effect(() => {
      const token = this.paramMap()?.get('token') ?? null;
      if (token && token !== this.activeToken) {
        this.activeToken = token;
        this.loadPublicBoard(token, true);
        void this.realtimeService.connectShare(token);
      }
    });

    this.realtimeService.events$
      .pipe(debounceTime(180), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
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
    const map = this.labelLookup();
    return card.labelIds
      .map((id) => map.get(id))
      .filter((l): l is PublicLabelDto => l !== undefined);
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
    return new Date(card.dueDate).getTime() < Date.now();
  }

  protected priorityLabel(priority: CardPriority): string {
    return PRIORITY_LABELS[priority];
  }

  protected priorityColor(priority: CardPriority): string {
    return PRIORITY_COLORS[priority];
  }

  protected openCard(card: PublicCardSummaryDto): void {
    this.selectedCard.set(card);
  }

  protected closeCard(): void {
    this.selectedCard.set(null);
  }

  protected renderDescription(markdown: string | null): string {
    return renderMarkdownPreview(markdown);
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
          this.mobileActiveColumnId.set(dto.columns[0].id);
        }
        const open = this.selectedCard();
        if (open) {
          const freshCard = dto.cards.find((c) => c.id === open.id) ?? null;
          this.selectedCard.set(freshCard);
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
}
