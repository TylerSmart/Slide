import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { CardPriorities } from '../../../core/models/board.models';
import { CardSummaryDto } from '../../../core/models/card.models';
import {
  CardResolutionDialogComponent,
  CardResolutionDialogData,
} from './card-resolution-dialog.component';

function makeSummary(id: string, cardKey: string, title: string): CardSummaryDto {
  return {
    id,
    boardId: 'b-1',
    columnId: 'c-1',
    swimlaneId: null,
    cardNumber: 1,
    cardKey,
    title,
    position: 'V',
    priority: CardPriorities.None,
    startDate: null,
    dueDate: null,
    completedAt: null,
    storyPoints: null,
    coverColor: null,
    coverAttachmentId: null,
    isArchived: false,
    archivedAt: null,
    labelIds: [],
    assignees: [],
    checklistItemCount: 0,
    completedChecklistItemCount: 0,
    commentCount: 0,
    attachmentCount: 0,
    linkCount: 0,
    isBlocked: false,
    activeBlockerCount: 0,
    createdAt: '',
    modifiedAt: '',
    customFieldValues: [],
    totalTrackedSeconds: 0,
  };
}

describe('CardResolutionDialogComponent', () => {
  let fixture: ComponentFixture<CardResolutionDialogComponent>;
  let component: CardResolutionDialogComponent;
  const mockDialogRef = { close: vi.fn() };

  const dialogData: CardResolutionDialogData = {
    cardKey: 'BUG-2',
    cardTitle: 'Duplicate login crash',
    targetColumnTitle: 'Verified',
    resolutionOptions: ['Completed', "Won't Do", 'Duplicate', 'Cannot Reproduce'],
    candidateCards: [
      makeSummary('card-1', 'BUG-1', 'Root login crash'),
      makeSummary('card-2', 'BUG-2', 'Duplicate login crash'),
    ],
    currentCardId: 'card-2',
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();

    await TestBed.configureTestingModule({
      imports: [CardResolutionDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MAT_DIALOG_DATA, useValue: dialogData },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CardResolutionDialogComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('defaults to first option, shows duplicate picker only for Duplicate resolution, and excludes current card', () => {
    expect(component['selectedResolution']()).toBe('Completed');
    expect(
      fixture.nativeElement.querySelector('[data-testid="resolution-duplicate-select"]'),
    ).toBeNull();

    component['onResolutionChange']('Duplicate');
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="resolution-duplicate-select"]'),
    ).toBeTruthy();
    expect(component['candidateTargets']().map((c) => c.id)).toEqual(['card-1']);

    component['duplicateOfCardId'].set('card-1');
    const textarea = fixture.nativeElement.querySelector(
      '[data-testid="resolution-comment-input"]',
    ) as HTMLTextAreaElement;
    textarea.value = 'Tracked under BUG-1.';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="resolution-confirm-btn"]',
      ) as HTMLButtonElement
    ).click();

    expect(mockDialogRef.close).toHaveBeenCalledWith({
      resolution: 'Duplicate',
      closingCommentMarkdown: 'Tracked under BUG-1.',
      duplicateOfCardId: 'card-1',
    });
  });

  it('closes undefined when canceled', () => {
    (
      fixture.nativeElement.querySelector(
        '[data-testid="resolution-cancel-btn"]',
      ) as HTMLButtonElement
    ).click();
    expect(mockDialogRef.close).toHaveBeenCalledWith();
  });
});
