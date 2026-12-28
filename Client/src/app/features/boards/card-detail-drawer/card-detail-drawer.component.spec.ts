import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardDetailDto,
  BoardRoles,
  CardActivityTypes,
  CardDensities,
  CardLinkDirections,
  CardPriorities,
  CardRecurrenceFrequencies,
  CardRecurrenceModes,
  ColumnStages,
  RecurrenceIntervalUnits,
} from '../../../core/models/board.models';
import { CardDetailDto } from '../../../core/models/card.models';
import { AuthService } from '../../../core/services/auth/auth.service';
import { CardCollaborationService } from '../../../core/services/card-collaboration/card-collaboration.service';
import { CardService } from '../../../core/services/card/card.service';
import { CustomFieldService } from '../../../core/services/custom-field/custom-field.service';
import { TimeTrackingService } from '../../../core/services/time-tracking/time-tracking.service';
import {
  MINIMAL_CHORES_FEATURES,
  formatRecurrenceDateShort,
} from '../../../core/utils/board-features';
import { CardDetailDrawerComponent } from './card-detail-drawer.component';

describe('CardDetailDrawerComponent', () => {
  let fixture: ComponentFixture<CardDetailDrawerComponent>;
  let component: CardDetailDrawerComponent;

  const mockBoard: BoardDetailDto = {
    id: 'b-1',
    title: 'Slide Roadmap',
    description: null,
    keyPrefix: 'SLD',
    icon: 'view_kanban',
    accentColor: '#2563eb',
    backgroundType: BoardBackgroundTypes.Default,
    backgroundValue: null,
    defaultCardDensity: CardDensities.Comfortable,
    role: BoardRoles.Owner,
    isFavorite: false,
    folderId: null,
    isArchived: false,
    archivedAt: null,
    createdAt: '',
    modifiedAt: '',
    members: [
      {
        userId: 'u-1',
        username: 'alice',
        role: BoardRoles.Owner,
        isFavorite: false,
        folderId: null,
      },
    ],
    columns: [
      {
        id: 'c-1',
        boardId: 'b-1',
        title: 'To Do',
        position: 'V',
        color: null,
        icon: null,
        wipLimit: null,
        enforceWipLimit: false,
        stage: ColumnStages.Active,
        isCollapsed: false,
        isArchived: false,
        archivedAt: null,
      },
    ],
    swimlanes: [],
    labels: [{ id: 'l-1', boardId: 'b-1', name: 'Feature', color: '#2563eb' }],
    cards: [],
    customFields: [],
    savedViews: [],
  };

  const mockCard: CardDetailDto = {
    id: 'card-1',
    boardId: 'b-1',
    columnId: 'c-1',
    swimlaneId: null,
    cardNumber: 1,
    cardKey: 'SLD-1',
    title: 'Build Card Drawer',
    descriptionMarkdown: '**Markdown** works',
    position: 'V',
    priority: CardPriorities.High,
    startDate: null,
    dueDate: null,
    completedAt: null,
    storyPoints: 3,
    coverColor: null,
    coverAttachmentId: null,
    isArchived: false,
    archivedAt: null,
    isBlocked: false,
    activeBlockerCount: 0,
    labelIds: ['l-1'],
    assignees: [{ userId: 'u-1', username: 'alice' }],
    checklists: [],
    comments: [],
    activities: [],
    attachments: [],
    links: [],
    createdAt: '2026-12-17T00:00:00Z',
    modifiedAt: '2026-12-17T00:00:00Z',
    customFieldValues: [],
    timeEntries: [],
    totalTrackedSeconds: 0,
  };

  const mockCardService = {
    getCard: vi.fn(),
    updateCard: vi.fn(),
    moveCard: vi.fn(),
    requeueCard: vi.fn(),
    createChecklist: vi.fn(),
    updateChecklistItem: vi.fn(),
    createComment: vi.fn(),
  };
  const mockCollaborationService = {
    uploadAttachment: vi.fn(),
    downloadAttachment: vi.fn(),
    getThumbnailObjectUrl: vi.fn().mockReturnValue(of('blob:thumb')),
    setCardCover: vi.fn(),
    clearCardCover: vi.fn(),
    deleteAttachment: vi.fn(),
    createLink: vi.fn(),
    deleteLink: vi.fn(),
  };
  const mockAuthService = { currentUser: () => ({ id: 'u-1', username: 'alice' }) };
  const mockDialog = { open: vi.fn(), openDialogs: [] };
  const mockSnackBar = { open: vi.fn() };

  beforeEach(async () => {
    localStorage.removeItem('slide.cardDetail.expanded');
    localStorage.removeItem('slide.markdownEditor.mode');
    mockCardService.updateCard.mockClear();
    mockCardService.moveCard.mockClear();
    mockCardService.requeueCard.mockClear();
    mockCardService.createComment.mockClear();
    mockDialog.open.mockClear();

    await TestBed.configureTestingModule({
      imports: [CardDetailDrawerComponent],
      providers: [
        { provide: CardService, useValue: mockCardService },
        { provide: CardCollaborationService, useValue: mockCollaborationService },
        {
          provide: CustomFieldService,
          useValue: { setCardValues: vi.fn().mockReturnValue(of([])) },
        },
        {
          provide: TimeTrackingService,
          useValue: {
            startTimer: vi.fn().mockReturnValue(of({})),
            stopTimer: vi.fn().mockReturnValue(of({})),
            logManualTime: vi.fn().mockReturnValue(of({})),
            updateTimeEntry: vi.fn().mockReturnValue(of({})),
            deleteTimeEntry: vi.fn().mockReturnValue(of(undefined)),
          },
        },
        { provide: AuthService, useValue: mockAuthService },
        { provide: MatDialog, useValue: mockDialog },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CardDetailDrawerComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('board', mockBoard);
    fixture.componentRef.setInput('card', mockCard);
    fixture.detectChanges();
  });

  const enterEditMode = () => {
    const btn = fixture.nativeElement.querySelector(
      '[data-testid="view-mode-edit-btn"]',
    ) as HTMLButtonElement | null;
    expect(btn).toBeTruthy();
    btn!.click();
    fixture.detectChanges();
  };

  it('renders card key, title, and saves updated card details', () => {
    const updatedCard = { ...mockCard, title: 'Updated Drawer Title' };
    mockCardService.updateCard.mockReturnValue(of(updatedCard));

    const updatedSpy = vi.fn();
    component.cardUpdated.subscribe(updatedSpy);

    expect(fixture.nativeElement.textContent).toContain('SLD-1');
    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeTruthy();
    enterEditMode();

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'Updated Drawer Title';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector('[data-testid="save-card-btn"]') as HTMLButtonElement
    ).click();

    expect(mockCardService.updateCard).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      expect.objectContaining({ title: 'Updated Drawer Title' }),
    );
    expect(updatedSpy).toHaveBeenCalledWith(updatedCard);
  });

  it('handles numeric and null storyPoints emitted by number input', () => {
    const updatedCard = { ...mockCard, storyPoints: 5 };
    mockCardService.updateCard.mockReturnValue(of(updatedCard));

    enterEditMode();
    component['form'].controls.storyPoints.setValue(5);
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector('[data-testid="save-card-btn"]') as HTMLButtonElement
    ).click();

    expect(mockCardService.updateCard).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      expect.objectContaining({ storyPoints: 5 }),
    );
  });

  it('renders clean read-only view mode without disabled form controls when canEdit is false and styles activities as cards', () => {
    fixture.componentRef.setInput('canEdit', false);
    fixture.componentRef.setInput('card', {
      ...mockCard,
      activities: [
        {
          id: 'act-1',
          boardId: 'b-1',
          cardId: 'card-1',
          actorUserId: 'u-1',
          actorUsername: 'alice',
          eventType: CardActivityTypes.Moved,
          fromColumnId: 'c-1',
          toColumnId: 'c-1',
          fromStage: ColumnStages.Active,
          toStage: ColumnStages.Active,
          summary: 'Moved SLD-1 to To Do',
          occurredAt: '2026-12-18T12:00:00Z',
        },
      ],
    });
    fixture.detectChanges();

    const viewContainer = fixture.nativeElement.querySelector('[data-testid="card-view-mode"]');
    expect(viewContainer).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-status-pill"]')?.textContent,
    ).toContain('To Do');
    expect(fixture.nativeElement.querySelector('form.card-details-form')).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="toggle-card-edit-mode-btn"]'),
    ).toBeNull();
    expect(fixture.nativeElement.querySelector('input, textarea')).toBeNull();

    const activityCards = fixture.nativeElement.querySelectorAll('[data-testid="activity-card"]');
    expect(activityCards.length).toBe(1);
    expect(activityCards[0].textContent).toContain('alice');
    expect(activityCards[0].textContent).toContain('Moved SLD-1 to To Do');
  });

  it('toggles between edit and view mode when canEdit is true and persists expanded state', () => {
    const toggleBtn = fixture.nativeElement.querySelector(
      '[data-testid="toggle-card-edit-mode-btn"]',
    ) as HTMLButtonElement;
    expect(toggleBtn).toBeTruthy();
    expect(toggleBtn.getAttribute('aria-label')).toBe('Switch to edit mode');
    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('form.card-details-form')).toBeNull();

    enterEditMode();
    expect(fixture.nativeElement.querySelector('form.card-details-form')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeNull();

    toggleBtn.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('form.card-details-form')).toBeNull();

    toggleBtn.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('form.card-details-form')).toBeTruthy();

    // Switching to another card resets back to read-only view mode
    fixture.componentRef.setInput('card', { ...mockCard, id: 'card-2', cardKey: 'SLD-2' });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('form.card-details-form')).toBeNull();

    const expandBtn = fixture.nativeElement.querySelector(
      '[data-testid="toggle-drawer-expand-btn"]',
    ) as HTMLButtonElement;
    expandBtn.click();
    fixture.detectChanges();
    expect(localStorage.getItem('slide.cardDetail.expanded')).toBe('true');

    const secondFixture = TestBed.createComponent(CardDetailDrawerComponent);
    secondFixture.componentRef.setInput('board', mockBoard);
    secondFixture.componentRef.setInput('card', { ...mockCard, coverColor: '#dc2626' });
    secondFixture.detectChanges();
    const expandedDrawer = secondFixture.nativeElement.querySelector(
      '[data-testid="card-detail-drawer"]',
    ) as HTMLElement | null;
    expect(expandedDrawer?.classList.contains('is-expanded')).toBe(true);
    expect(expandedDrawer?.querySelector('.card-cover-banner')).toBeTruthy();
    localStorage.removeItem('slide.cardDetail.expanded');
  });

  it('allows multi-level parent selection excluding descendants and shows child items composer on non-Epic cards', () => {
    const epicSummary = {
      ...mockCard,
      id: 'epic-1',
      cardNumber: 10,
      cardKey: 'SLD-10',
      title: 'Platform Epic',
      workItemTypeId: 'wit-epic',
      workItemTypeName: 'Epic',
      workItemTypeHierarchyLevel: 1,
      parentCardId: null,
      checklistItemCount: 0,
      completedChecklistItemCount: 0,
      commentCount: 0,
      attachmentCount: 0,
      linkCount: 0,
    };
    const peerStory = {
      ...epicSummary,
      id: 'story-2',
      cardNumber: 2,
      cardKey: 'SLD-2',
      title: 'Peer Story',
      workItemTypeId: 'wit-story',
      workItemTypeName: 'Story',
      workItemTypeHierarchyLevel: 0,
      parentCardId: 'epic-1',
    };
    const childTask = {
      ...peerStory,
      id: 'task-3',
      cardNumber: 3,
      cardKey: 'SLD-3',
      title: 'Nested Subtask',
      parentCardId: 'card-1',
    };

    fixture.componentRef.setInput('board', {
      ...mockBoard,
      workItemTypes: [
        {
          id: 'wit-epic',
          boardId: 'b-1',
          name: 'Epic',
          icon: 'bolt',
          color: '#9333ea',
          description: null,
          hierarchyLevel: 1,
          isDefault: false,
          position: '7',
          allowedStatusIds: [],
        },
        {
          id: 'wit-story',
          boardId: 'b-1',
          name: 'Story',
          icon: 'bookmark',
          color: '#16a34a',
          description: null,
          hierarchyLevel: 0,
          isDefault: true,
          position: 'V',
          allowedStatusIds: [],
        },
      ],
    });
    fixture.componentRef.setInput('boardCards', [epicSummary, peerStory, childTask]);
    fixture.detectChanges();
    enterEditMode();

    expect(fixture.nativeElement.querySelector('[data-testid="drawer-child-items"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-add-child-input"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-add-child-type-select"]'),
    ).toBeTruthy();

    const parentIds = component['availableParentCards']().map((c) => c.id);
    expect(parentIds).toEqual(['epic-1', 'story-2']);
    expect(parentIds).not.toContain('task-3');
  });

  it('uses Angular Material datepickers instead of native date inputs and saves dueDate as midday UTC ISO', () => {
    const updatedCard = { ...mockCard, dueDate: '2026-12-24T12:00:00.000Z' };
    mockCardService.updateCard.mockReturnValue(of(updatedCard));

    enterEditMode();
    expect(fixture.nativeElement.querySelectorAll('input[type="date"]').length).toBe(0);
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-start-date-input"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-due-date-input"]'),
    ).toBeTruthy();
    expect(fixture.nativeElement.querySelectorAll('mat-datepicker-toggle').length).toBe(2);

    component['form'].controls.dueDate.setValue(new Date(2026, 11, 24));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector('[data-testid="save-card-btn"]') as HTMLButtonElement
    ).click();

    expect(mockCardService.updateCard).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      expect.objectContaining({ dueDate: '2026-12-24T12:00:00.000Z' }),
    );

    component['form'].controls.dueDate.setValue(null);
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector('[data-testid="save-card-btn"]') as HTMLButtonElement
    ).click();

    expect(mockCardService.updateCard).toHaveBeenLastCalledWith(
      'b-1',
      'card-1',
      expect.objectContaining({ dueDate: null }),
    );
  });

  it('closes an open Material datepicker on Escape without closing the drawer', async () => {
    const closedSpy = vi.fn();
    component.closed.subscribe(closedSpy);

    enterEditMode();
    const toggleButtons = fixture.nativeElement.querySelectorAll(
      'mat-datepicker-toggle button',
    ) as NodeListOf<HTMLButtonElement>;
    expect(toggleButtons.length).toBeGreaterThanOrEqual(2);
    toggleButtons[1].click();
    fixture.detectChanges();

    const popup = document.querySelector('.mat-datepicker-popup');
    expect(popup).toBeTruthy();

    const target = (popup?.querySelector('button.mat-calendar-body-cell') ??
      document.body) as HTMLElement;
    target.dispatchEvent(
      new KeyboardEvent('keydown', {
        key: 'Escape',
        code: 'Escape',
        keyCode: 27,
        bubbles: true,
        cancelable: true,
      }),
    );
    fixture.detectChanges();

    expect(closedSpy).not.toHaveBeenCalled();

    await new Promise((resolve) => setTimeout(resolve, 250));
    fixture.detectChanges();
    expect(document.querySelector('.mat-datepicker-popup')).toBeNull();

    document.body.dispatchEvent(
      new KeyboardEvent('keydown', {
        key: 'Escape',
        code: 'Escape',
        keyCode: 27,
        bubbles: true,
        cancelable: true,
      }),
    );
    expect(closedSpy).toHaveBeenCalledTimes(1);
  });

  it('displays days in column pill in header and view mode metadata grid', () => {
    const fiveDaysAgo = new Date(Date.now() - (5 * 86_400_000 + 3_600_000)).toISOString();
    fixture.componentRef.setInput('card', { ...mockCard, columnEnteredAt: fiveDaysAgo });
    fixture.detectChanges();

    const headerPill = fixture.nativeElement.querySelector(
      '[data-testid="drawer-column-age"]',
    ) as HTMLElement;
    expect(headerPill.textContent).toContain('5 days in column');

    const viewMeta = fixture.nativeElement.querySelector(
      '[data-testid="view-meta-column-age"]',
    ) as HTMLElement;
    expect(viewMeta.textContent).toContain('5 days');
  });

  it('supports switching Description to Markdown mode and posting Markdown comments', () => {
    enterEditMode();
    const descSection = fixture.nativeElement.querySelector(
      '[data-testid="description-section"]',
    ) as HTMLElement;
    expect(descSection.querySelector('[data-testid="description-input"]')?.innerHTML).toContain(
      '<strong>Markdown</strong>',
    );

    (
      descSection.querySelector('[data-testid="md-mode-markdown"] button') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const descTextarea = descSection.querySelector(
      'textarea[data-testid="description-input"]',
    ) as HTMLTextAreaElement;
    expect(descTextarea.value).toBe('**Markdown** works');
    descTextarea.value = '## Plan\n- [x] Shipped';
    descTextarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(component['form'].controls.descriptionMarkdown.value).toBe('## Plan\n- [x] Shipped');

    mockCardService.createComment.mockReturnValue(of({ id: 'cm-1' }));
    mockCardService.getCard.mockReturnValue(of(mockCard));
    const commentComposer = fixture.nativeElement.querySelector('.comment-composer') as HTMLElement;
    (
      commentComposer.querySelector('[data-testid="md-mode-markdown"] button') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const commentTextarea = commentComposer.querySelector(
      'textarea[data-testid="comment-input"]',
    ) as HTMLTextAreaElement;
    commentTextarea.value = 'Reviewed `PKCE` with @maya.chen';
    commentTextarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector('[data-testid="post-comment-btn"]') as HTMLButtonElement
    ).click();
    expect(mockCardService.createComment).toHaveBeenCalledWith('b-1', 'card-1', {
      bodyMarkdown: 'Reviewed `PKCE` with @maya.chen',
    });
    localStorage.removeItem('slide.markdownEditor.mode');
  });

  it('hides software fields on minimal chore boards, shows Repeat/Requeue, and invokes Requeue Now', () => {
    const doneCol = {
      id: 'c-done',
      boardId: 'b-1',
      title: 'Done',
      position: 'W',
      color: '#16a34a',
      icon: null,
      wipLimit: null,
      enforceWipLimit: false,
      stage: ColumnStages.Done,
      isCollapsed: false,
      isArchived: false,
      archivedAt: null,
    };
    const minimalBoard: BoardDetailDto = {
      ...mockBoard,
      columns: [...mockBoard.columns, doneCol],
      featureSettings: MINIMAL_CHORES_FEATURES,
    };
    const choreCard: CardDetailDto = {
      ...mockCard,
      columnId: 'c-done',
      recurrenceFrequency: CardRecurrenceFrequencies.Weekly,
      recurrenceIntervalDays: 7,
      recurrenceMode: CardRecurrenceModes.AfterCompletion,
      recurrenceTargetColumnId: 'c-1',
      nextRequeueAt: new Date(Date.now() + 7 * 86_400_000).toISOString(),
      recurrenceResetChecklists: true,
    };

    fixture.componentRef.setInput('board', minimalBoard);
    fixture.componentRef.setInput('card', choreCard);
    fixture.detectChanges();
    enterEditMode();

    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-start-date-input"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-due-date-input"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-work-type-select"]'),
    ).toBeNull();
    expect(fixture.nativeElement.querySelector('[data-testid="comment-input"]')).toBeNull();

    const recurrenceSection = fixture.nativeElement.querySelector(
      '[data-testid="drawer-recurrence-section"]',
    ) as HTMLElement;
    expect(recurrenceSection).toBeTruthy();

    fixture.componentRef.setInput('card', {
      ...choreCard,
      columnId: 'c-1',
      nextRequeueAt: null,
    });
    fixture.detectChanges();
    component['form'].controls.recurrenceRequeueImmediately.setValue(true);
    fixture.detectChanges();
    const immediateNote = fixture.nativeElement.querySelector(
      '[data-testid="drawer-recurrence-immediate-note"]',
    ) as HTMLElement;
    expect(immediateNote).toBeTruthy();
    expect(immediateNote.textContent).toContain('completion date');

    component['form'].controls.recurrenceMode.setValue(CardRecurrenceModes.FixedSchedule);
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-recurrence-immediate-note"]')
        ?.textContent,
    ).toContain('fixed schedule date');

    fixture.componentRef.setInput('card', choreCard);
    fixture.detectChanges();

    const requeuedCard: CardDetailDto = {
      ...choreCard,
      id: 'card-2',
      cardNumber: 2,
      cardKey: 'SLD-2',
      columnId: 'c-1',
      dueDate: '2026-12-18T12:00:00.000Z',
      nextRequeueAt: null,
      lastRequeuedAt: new Date().toISOString(),
    };
    mockCardService.requeueCard.mockReturnValue(of(requeuedCard));
    const updatedSpy = vi.fn();
    component.cardUpdated.subscribe(updatedSpy);

    const requeueBtn = fixture.nativeElement.querySelector(
      '[data-testid="drawer-requeue-now-btn"]',
    ) as HTMLButtonElement;
    expect(requeueBtn).toBeTruthy();
    requeueBtn.click();

    expect(mockCardService.requeueCard).toHaveBeenCalledWith('b-1', 'card-1');
    expect(updatedSpy).toHaveBeenCalledWith(requeuedCard);
    expect(mockSnackBar.open).toHaveBeenCalledWith(
      'Requeued SLD-1 as SLD-2',
      'Close',
      expect.any(Object),
    );

    // Legacy Chores boards saved with dates=false still allow editing and viewing Due Date
    fixture.componentRef.setInput('board', {
      ...minimalBoard,
      featureSettings: { ...MINIMAL_CHORES_FEATURES, dates: false },
    });
    fixture.componentRef.setInput('card', requeuedCard);
    fixture.detectChanges();

    // Switching to requeuedCard (new id) resets back to read-only view
    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeTruthy();
    expect(fixture.nativeElement.textContent).toContain('Due Date');
    expect(fixture.nativeElement.textContent).toContain('Dec 18, 2026');

    enterEditMode();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-start-date-input"]'),
    ).toBeNull();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-due-date-input"]'),
    ).toBeTruthy();
  });

  it('prompts for resolution on Done transitions in drawer, displays badge, and saves resolution edits', () => {
    const doneCol = {
      id: 'c-done',
      boardId: 'b-1',
      title: 'Done',
      position: 'W',
      color: '#16a34a',
      icon: null,
      wipLimit: null,
      enforceWipLimit: false,
      stage: ColumnStages.Done,
      isCollapsed: false,
      isArchived: false,
      archivedAt: null,
    };
    const resBoard: BoardDetailDto = {
      ...mockBoard,
      columns: [...mockBoard.columns, doneCol],
      featureSettings: {
        priority: true,
        storyPoints: true,
        dates: true,
        coverBanner: true,
        labels: true,
        assignees: true,
        workItemTypes: true,
        hierarchy: true,
        checklists: true,
        timeTracking: true,
        attachments: true,
        links: true,
        comments: true,
        activity: true,
        columnAge: true,
        recurrence: false,
        treeView: true,
        calendarView: true,
        analyticsView: true,
        promptForResolutionOnDone: true,
        resolutionOptions: ['Completed', "Won't Do", 'Duplicate'],
      },
    };
    fixture.componentRef.setInput('board', resBoard);
    fixture.detectChanges();

    mockDialog.open.mockReturnValue({ afterClosed: () => of(undefined) });
    component['onColumnChange']('c-done');
    expect(mockDialog.open).toHaveBeenCalledTimes(1);
    expect(mockCardService.moveCard).not.toHaveBeenCalled();

    const movedDoneSummary = { ...mockCard, columnId: 'c-done', resolution: "Won't Do" };
    const doneCardDetail: CardDetailDto = {
      ...mockCard,
      columnId: 'c-done',
      resolution: "Won't Do",
    };
    mockCardService.moveCard.mockReturnValue(of(movedDoneSummary));
    mockCardService.getCard.mockReturnValue(of(doneCardDetail));
    mockDialog.open.mockReturnValue({
      afterClosed: () =>
        of({
          resolution: "Won't Do",
          closingCommentMarkdown: 'Out of scope',
          duplicateOfCardId: null,
        }),
    });

    component['onColumnChange']('c-done');
    expect(mockCardService.moveCard).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      expect.objectContaining({
        targetColumnId: 'c-done',
        resolution: "Won't Do",
        closingCommentMarkdown: 'Out of scope',
      }),
    );

    fixture.componentRef.setInput('card', doneCardDetail);
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-resolution-badge"]')?.textContent,
    ).toContain("Won't Do");
    enterEditMode();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-resolution-select"]'),
    ).toBeTruthy();

    component['form'].controls.resolution.setValue('Completed');
    mockCardService.updateCard.mockReturnValue(of({ ...doneCardDetail, resolution: 'Completed' }));
    component['saveCard']();
    expect(mockCardService.updateCard).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      expect.objectContaining({
        resolution: 'Completed',
        updateResolution: true,
      }),
    );

    (
      fixture.nativeElement.querySelector(
        '[data-testid="toggle-card-edit-mode-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelector('[data-testid="view-meta-resolution"]')?.textContent,
    ).toContain("Won't Do");
  });

  it('renders multi-line activity summaries as a bulleted change list and single-line summaries cleanly', () => {
    const activityCard: CardDetailDto = {
      ...mockCard,
      activities: [
        {
          id: 'act-multi',
          boardId: 'b-1',
          cardId: 'card-1',
          actorUserId: 'u-1',
          actorUsername: 'maya.chen',
          eventType: CardActivityTypes.Updated,
          fromColumnId: null,
          toColumnId: null,
          fromStage: null,
          toStage: null,
          summary: 'Priority: Medium -> High\nAdded label Urgent\nStory points: 3 -> 5',
          occurredAt: '2026-12-18T12:00:00Z',
        },
        {
          id: 'act-assign',
          boardId: 'b-1',
          cardId: 'card-1',
          actorUserId: 'u-1',
          actorUsername: 'maya.chen',
          eventType: CardActivityTypes.Assigned,
          fromColumnId: null,
          toColumnId: null,
          fromStage: null,
          toStage: null,
          summary: 'Assigned alex.rivera',
          occurredAt: '2026-12-18T11:00:00Z',
        },
      ],
    };

    fixture.componentRef.setInput('card', activityCard);
    fixture.detectChanges();

    const cards = Array.from(
      fixture.nativeElement.querySelectorAll(
        '[data-testid="activity-card"]',
      ) as NodeListOf<HTMLElement>,
    );
    expect(cards.length).toBe(2);

    const multiListItems = Array.from(
      cards[0].querySelectorAll(
        '[data-testid="activity-change-list"] li',
      ) as NodeListOf<HTMLElement>,
    ).map((el) => el.textContent?.trim());
    expect(multiListItems).toEqual([
      'Priority: Medium -> High',
      'Added label Urgent',
      'Story points: 3 -> 5',
    ]);
    expect(cards[0].querySelector('.activity-card-summary')).toBeNull();

    expect(cards[1].querySelector('[data-testid="activity-change-list"]')).toBeNull();
    expect(cards[1].querySelector('.activity-card-summary')?.textContent?.trim()).toBe(
      'Assigned alex.rivera',
    );
    expect(cards[1].querySelector('.activity-type-pill')?.textContent?.trim()).toBe('Assigned');
  });

  it('renders structured before/after pills, color swatches, list chips, and expandable description panes', () => {
    const longNewDescription = 'Line 1\nLine 2\nLine 3\nLine 4\nLine 5\n' + 'x'.repeat(200);
    const structuredCard: CardDetailDto = {
      ...mockCard,
      activities: [
        {
          id: 'act-structured',
          boardId: 'b-1',
          cardId: 'card-1',
          actorUserId: 'u-1',
          actorUsername: 'maya.chen',
          eventType: CardActivityTypes.Updated,
          fromColumnId: null,
          toColumnId: null,
          fromStage: null,
          toStage: null,
          summary: 'Priority: None -> High',
          occurredAt: '2026-12-18T12:30:00Z',
          changes: [
            { field: 'Story points', oldValue: null, newValue: '5', kind: 'field' },
            { field: 'Cover color', oldValue: '#2563eb', newValue: '#16a34a', kind: 'color' },
            {
              field: 'Labels',
              oldValue: null,
              newValue: null,
              kind: 'list',
              removed: ['Backlog'],
              added: ['Frontend', 'Urgent'],
            },
            {
              field: 'Description',
              oldValue: 'Initial summary',
              newValue: longNewDescription,
              kind: 'text',
            },
          ],
        },
      ],
    };

    fixture.componentRef.setInput('card', structuredCard);
    fixture.detectChanges();

    const diffList = fixture.nativeElement.querySelector(
      '[data-testid="activity-diff-list"]',
    ) as HTMLElement;
    expect(diffList).toBeTruthy();

    const rows = Array.from(
      diffList.querySelectorAll('.activity-diff-row') as NodeListOf<HTMLElement>,
    );
    expect(rows.length).toBe(4);

    // Row 0: nullable oldValue -> newValue pill
    expect(rows[0].querySelector('[data-testid="activity-diff-field"]')?.textContent?.trim()).toBe(
      'Story points',
    );
    const storyBefore = rows[0].querySelector(
      '[data-testid="activity-diff-before"]',
    ) as HTMLElement;
    expect(storyBefore.textContent?.trim()).toBe('Empty');
    expect(storyBefore.classList.contains('is-empty')).toBe(true);
    expect(rows[0].querySelector('[data-testid="activity-diff-after"]')?.textContent?.trim()).toBe(
      '5',
    );

    // Row 1: color swatches rendered
    expect(rows[1].querySelectorAll('.diff-color-swatch').length).toBe(2);

    // Row 2: removed and added chips
    const removed = Array.from(
      rows[2].querySelectorAll('[data-testid="activity-diff-removed"]') as NodeListOf<HTMLElement>,
    ).map((el) => el.textContent?.trim());
    const added = Array.from(
      rows[2].querySelectorAll('[data-testid="activity-diff-added"]') as NodeListOf<HTMLElement>,
    ).map((el) => el.textContent?.trim());
    expect(removed.some((t) => t?.includes('Backlog'))).toBe(true);
    expect(added.some((t) => t?.includes('Frontend'))).toBe(true);
    expect(added.some((t) => t?.includes('Urgent'))).toBe(true);

    // Row 3: multiline Description Before/After panes with expand toggle
    expect(rows[3].querySelector('[data-testid="activity-diff-before"]')?.textContent).toContain(
      'Initial summary',
    );
    expect(rows[3].querySelector('[data-testid="activity-diff-after"]')?.textContent).toContain(
      'Line 1',
    );
    const toggleBtn = rows[3].querySelector(
      '[data-testid="activity-diff-toggle-btn"]',
    ) as HTMLButtonElement;
    expect(toggleBtn).toBeTruthy();
    expect(toggleBtn.textContent?.trim()).toBe('Show full text');
    expect(rows[3].querySelector('.diff-pane-content.is-clamped')).toBeTruthy();

    toggleBtn.click();
    fixture.detectChanges();
    expect(toggleBtn.textContent?.trim()).toBe('Show less');
    expect(rows[3].querySelector('.diff-pane-content.is-clamped')).toBeNull();
  });

  it('places Save Card Details button in the footer row with Archive and Delete and defaults repeat mode to AfterCompletion with immediate toggle ON', () => {
    enterEditMode();
    const footer = fixture.nativeElement.querySelector('footer.drawer-footer') as HTMLElement;
    expect(footer).toBeTruthy();
    expect(footer.querySelector('[data-testid="drawer-archive-btn"]')).toBeTruthy();
    expect(footer.querySelector('[data-testid="drawer-delete-btn"]')).toBeTruthy();
    expect(footer.querySelector('[data-testid="save-card-btn"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('form.card-details-form .save-row')).toBeNull();
    expect(
      fixture.nativeElement.querySelector('form.card-details-form [data-testid="save-card-btn"]'),
    ).toBeNull();

    expect(component['form'].controls.recurrenceMode.value).toBe(
      CardRecurrenceModes.AfterCompletion,
    );
    expect(component['form'].controls.recurrenceRequeueImmediately.value).toBe(true);
  });

  it('shows fixed-schedule anchor hint and preview in edit mode and Next due in view mode', () => {
    const recurringCard: CardDetailDto = {
      ...mockCard,
      dueDate: '2026-12-29T12:00:00.000Z',
      recurrenceFrequency: CardRecurrenceFrequencies.Custom,
      recurrenceIntervalUnit: RecurrenceIntervalUnits.Weeks,
      recurrenceIntervalValue: 2,
      recurrenceDaysOfWeek: 4,
      recurrenceMode: CardRecurrenceModes.FixedSchedule,
      recurrenceRequeueImmediately: true,
      nextRequeueAt: null,
    };

    fixture.componentRef.setInput('card', recurringCard);
    fixture.detectChanges();
    enterEditMode();

    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-recurrence-immediate-toggle"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-due-date-hint"]')?.textContent,
    ).toContain('Anchors the fixed schedule.');
    const previewText = fixture.nativeElement.querySelector(
      '[data-testid="drawer-recurrence-preview"]',
    )?.textContent;
    expect(previewText).toContain('Every 2 weeks on Tue');
    expect(previewText).toContain(formatRecurrenceDateShort(new Date(2026, 11, 29)));
    expect(previewText).toContain(formatRecurrenceDateShort(new Date(2027, 0, 12)));

    // View mode shows Next due date when recurrenceRequeueImmediately is true
    fixture.componentRef.setInput('canEdit', false);
    fixture.detectChanges();
    const viewMetaText = fixture.nativeElement.querySelector(
      '[data-testid="view-meta-recurrence"]',
    )?.textContent;
    expect(viewMetaText).toContain('Every 2 weeks on Tue');
    expect(viewMetaText).toContain(`Next due ${formatRecurrenceDateShort(new Date(2027, 0, 12))}`);
  });

  it('renders flag banner and maps Flagged/Unflagged activity visuals', () => {
    const flaggedCard: CardDetailDto = {
      ...mockCard,
      isFlagged: true,
      flagNote: 'Blocked by vendor outage',
      activities: [
        {
          id: 'act-flag',
          boardId: 'b-1',
          cardId: 'card-1',
          actorUserId: 'u-1',
          actorUsername: 'maya.chen',
          eventType: CardActivityTypes.Flagged,
          fromColumnId: null,
          toColumnId: null,
          fromStage: null,
          toStage: null,
          summary: 'Flagged SLD-1: Blocked by vendor outage',
          occurredAt: '2026-12-20T12:00:00Z',
        },
        {
          id: 'act-unflag',
          boardId: 'b-1',
          cardId: 'card-1',
          actorUserId: 'u-1',
          actorUsername: 'maya.chen',
          eventType: CardActivityTypes.Unflagged,
          fromColumnId: null,
          toColumnId: null,
          fromStage: null,
          toStage: null,
          summary: 'Removed flag from SLD-1',
          occurredAt: '2026-12-20T11:00:00Z',
        },
      ],
    };

    fixture.componentRef.setInput('card', flaggedCard);
    fixture.detectChanges();

    const banner = fixture.nativeElement.querySelector(
      '[data-testid="drawer-flag-banner"]',
    ) as HTMLElement;
    expect(banner).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-flag-note"]')?.textContent,
    ).toContain('Blocked by vendor outage');
    expect(fixture.nativeElement.querySelector('[data-testid="drawer-unflag-btn"]')).toBeTruthy();

    expect(component['activityVisual'](CardActivityTypes.Flagged)).toEqual({
      icon: 'flag',
      label: 'Flagged',
      tone: 'warning',
    });
    expect(component['activityVisual'](CardActivityTypes.Unflagged)).toEqual({
      icon: 'outlined_flag',
      label: 'Unflagged',
      tone: 'neutral',
    });
  });

  it('exposes Add Flag / Remove Flag and Copy Permalink inside the mobile overflow menu', async () => {
    const moreBtn = fixture.nativeElement.querySelector(
      '[data-testid="drawer-more-actions-btn"]',
    ) as HTMLButtonElement;
    expect(moreBtn).toBeTruthy();

    moreBtn.click();
    fixture.detectChanges();
    await fixture.whenStable();

    const flagMenuItem = document.querySelector(
      '[data-testid="drawer-menu-flag-btn"]',
    ) as HTMLButtonElement;
    const copyMenuItem = document.querySelector(
      '[data-testid="drawer-menu-copy-link-btn"]',
    ) as HTMLButtonElement;
    expect(flagMenuItem).toBeTruthy();
    expect(flagMenuItem.textContent).toContain('Add Flag...');
    expect(copyMenuItem).toBeTruthy();
    expect(copyMenuItem.textContent).toContain('Copy Permalink');

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();

    fixture.componentRef.setInput('card', { ...mockCard, isFlagged: true, flagNote: 'Wait' });
    fixture.detectChanges();
    moreBtn.click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(document.querySelector('[data-testid="drawer-menu-flag-btn"]')?.textContent).toContain(
      'Remove Flag...',
    );
  });

  it('computes child work item completion count using stage and supports View Mode quick collaboration', () => {
    const epicWithChildren: CardDetailDto = {
      ...mockCard,
      id: 'epic-1',
      cardKey: 'SLD-10',
      childCards: [
        {
          id: 'ch-1',
          cardKey: 'SLD-11',
          title: 'Child Open',
          columnId: 'c-1',
          columnTitle: 'To Do',
          stage: ColumnStages.Active,
          workItemTypeName: 'Task',
          workItemTypeIcon: 'check_box',
          workItemTypeColor: '#2563eb',
          priority: CardPriorities.Medium,
        },
        {
          id: 'ch-2',
          cardKey: 'SLD-12',
          title: 'Child Done',
          columnId: 'c-done',
          columnTitle: 'Done',
          stage: ColumnStages.Done,
          workItemTypeName: 'Task',
          workItemTypeIcon: 'check_box',
          workItemTypeColor: '#2563eb',
          priority: CardPriorities.Low,
        },
      ],
      checklists: [
        {
          id: 'cl-1',
          cardId: 'epic-1',
          title: 'Checklist',
          position: 'V',
          items: [
            {
              id: 'item-1',
              checklistId: 'cl-1',
              title: 'Verify stage count',
              isCompleted: false,
              position: 'V',
              dueDate: null,
              assigneeId: null,
              assigneeUsername: null,
            },
          ],
        },
      ],
    };

    mockCardService.createComment.mockReturnValue(of({ id: 'cm-1' }));
    mockCardService.getCard.mockReturnValue(of(epicWithChildren));

    fixture.componentRef.setInput('card', epicWithChildren);
    fixture.detectChanges();

    // Still defaults to Read-Only View Mode
    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('form.card-details-form')).toBeNull();

    const childHeading = fixture.nativeElement.querySelector(
      '[data-testid="drawer-child-items"] .sub-heading',
    ) as HTMLElement;
    expect(childHeading.textContent).toContain('1/2');

    // Timer toggle, interactive status pill, checklist toggle, and comment composer work in View Mode (single DOM instances)
    expect(
      fixture.nativeElement.querySelectorAll('[data-testid="card-timer-toggle-btn"]').length,
    ).toBe(1);
    expect(fixture.nativeElement.querySelectorAll('[data-testid="comment-input"]').length).toBe(1);
    expect(fixture.nativeElement.querySelector('[data-testid="drawer-status-pill"]')?.tagName).toBe(
      'BUTTON',
    );
    expect(fixture.nativeElement.querySelector('.checklist-items mat-checkbox')).toBeTruthy();
  });

  it('preserves dirty Edit Mode drafts on remote card updates, persists custom fields on Save Card Details, and supports local draft restore', () => {
    const customBoard: BoardDetailDto = {
      ...mockBoard,
      customFields: [
        {
          id: 'cf-1',
          boardId: 'b-1',
          name: 'Env',
          fieldType: 0,
          options: [],
          showOnCardFace: false,
          position: 'V',
          createdAt: '',
          modifiedAt: '',
        },
      ],
    };
    fixture.componentRef.setInput('board', customBoard);
    fixture.detectChanges();

    enterEditMode();
    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'Unsaved User Draft';
    titleInput.dispatchEvent(new Event('input'));
    component['setFieldText']('cf-1', 'Production');
    fixture.detectChanges();

    // Simulate SignalR push updating the same card while user has unsaved edits
    fixture.componentRef.setInput('card', {
      ...mockCard,
      title: 'Remote Teammate Title',
      modifiedAt: '2026-12-18T00:00:00Z',
    });
    fixture.detectChanges();

    expect(component['form'].controls.title.value).toBe('Unsaved User Draft');
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-remote-update-banner"]'),
    ).toBeTruthy();

    // Save Card Details also saves dirty custom fields
    const savedCard = { ...mockCard, title: 'Unsaved User Draft' };
    mockCardService.updateCard.mockReturnValue(of(savedCard));
    mockCardService.getCard.mockReturnValue(of(savedCard));
    (
      fixture.nativeElement.querySelector('[data-testid="save-card-btn"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const cfSvc = TestBed.inject(CustomFieldService);
    expect(cfSvc.setCardValues).toHaveBeenCalledWith('b-1', 'card-1', {
      values: [{ customFieldId: 'cf-1', textValue: 'Production' }],
    });
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-remote-update-banner"]'),
    ).toBeNull();

    // Local draft restore banner appears when reopening a card with saved draft
    localStorage.setItem(
      'slide.cardDraft.card-draft-2',
      JSON.stringify({
        title: 'Recovered Title',
        descriptionMarkdown: 'Recovered Desc',
        newCommentBody: 'Recovered Comment',
        savedAt: Date.now(),
      }),
    );
    fixture.componentRef.setInput('card', {
      ...mockCard,
      id: 'card-draft-2',
      cardKey: 'SLD-2',
      title: 'Server Title',
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeTruthy();
    const restoreBtn = fixture.nativeElement.querySelector(
      '[data-testid="drawer-restore-draft-btn"]',
    ) as HTMLButtonElement;
    expect(restoreBtn).toBeTruthy();
    restoreBtn.click();
    fixture.detectChanges();

    expect(component['form'].controls.title.value).toBe('Recovered Title');
    expect(component['newCommentBody']()).toBe('Recovered Comment');
    localStorage.removeItem('slide.cardDraft.card-draft-2');
  });

  it('saves estimatedMinutes, renders estimate burn progress, and supports inline time entry editing', () => {
    const timedCard: CardDetailDto = {
      ...mockCard,
      id: 'card-timed-1',
      estimatedMinutes: 60,
      totalTrackedSeconds: 5400,
      timeEntries: [
        {
          id: 'te-edit-1',
          boardId: 'b-1',
          cardId: 'card-timed-1',
          userId: 'u-1',
          username: 'alice',
          startedAt: '2026-12-17T08:00:00Z',
          endedAt: '2026-12-17T09:30:00Z',
          durationSeconds: 5400,
          note: 'Initial session',
          isManual: true,
          createdAt: '2026-12-17T08:00:00Z',
        },
      ],
    };
    fixture.componentRef.setInput('card', timedCard);
    fixture.detectChanges();

    // Burn progress shows overrun (90m / 60m = 150%) even in View Mode
    const progressEl = fixture.nativeElement.querySelector(
      '[data-testid="time-estimate-progress"]',
    ) as HTMLElement;
    expect(progressEl).toBeTruthy();
    expect(progressEl.classList.contains('is-overrun')).toBe(true);

    enterEditMode();
    const editBtn = fixture.nativeElement.querySelector(
      '[data-testid="time-entry-edit-btn"]',
    ) as HTMLButtonElement;
    editBtn.click();
    fixture.detectChanges();

    const minsInput = fixture.nativeElement.querySelector(
      '[data-testid="time-entry-edit-minutes"]',
    ) as HTMLInputElement;
    minsInput.value = '45';
    minsInput.dispatchEvent(new Event('input'));
    const noteInput = fixture.nativeElement.querySelector(
      '[data-testid="time-entry-edit-note"]',
    ) as HTMLInputElement;
    noteInput.value = 'Updated pairing note';
    noteInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const ttSvc = TestBed.inject(TimeTrackingService);
    mockCardService.getCard.mockReturnValue(of(timedCard));
    (
      fixture.nativeElement.querySelector(
        '[data-testid="time-entry-edit-save-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(ttSvc.updateTimeEntry).toHaveBeenCalledWith('b-1', 'card-timed-1', 'te-edit-1', {
      durationSeconds: 2700,
      note: 'Updated pairing note',
      updateNote: true,
    });
  });

  it('delegates clickable #CARD-KEY refs, edits checklist metadata, and uploads pasted markdown images', () => {
    const linkedSpy = vi.fn();
    component.openLinkedCard.subscribe(linkedSpy);
    const attId = '33333333-3333-3333-3333-333333333333';
    const richCard: CardDetailDto = {
      ...mockCard,
      descriptionMarkdown: 'Blocked by #SLD-9',
      checklists: [
        {
          id: 'cl-1',
          cardId: 'card-1',
          title: 'QA',
          position: 'V',
          items: [
            {
              id: 'cli-1',
              checklistId: 'cl-1',
              title: 'Verify mobile',
              isCompleted: false,
              position: 'V',
              dueDate: null,
              assigneeId: null,
              assigneeUsername: null,
            },
          ],
        },
      ],
    };
    fixture.componentRef.setInput('card', richCard);
    fixture.detectChanges();

    const refLink = fixture.nativeElement.querySelector('a.md-card-ref') as HTMLAnchorElement;
    expect(refLink).toBeTruthy();
    refLink.click();
    expect(linkedSpy).toHaveBeenCalledWith('SLD-9');

    enterEditMode();
    (
      fixture.nativeElement.querySelector(
        '[data-testid="checklist-item-edit-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const clInput = fixture.nativeElement.querySelector(
      '[data-testid="checklist-item-title-input"]',
    ) as HTMLInputElement;
    clInput.value = 'Verify 360px layout';
    clInput.dispatchEvent(new Event('input'));
    mockCardService.updateChecklistItem.mockReturnValue(of({}));
    mockCardService.getCard.mockReturnValue(of(richCard));
    (
      fixture.nativeElement.querySelector(
        '[data-testid="checklist-item-save-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(mockCardService.updateChecklistItem).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      'cl-1',
      'cli-1',
      {
        title: 'Verify 360px layout',
        isCompleted: false,
        dueDate: null,
        assigneeId: null,
      },
    );

    mockCollaborationService.uploadAttachment.mockReturnValue(
      of({
        id: attId,
        cardId: 'card-1',
        boardId: 'b-1',
        uploadedByUserId: 'u-1',
        uploadedByUsername: 'alice',
        originalFileName: 'paste.png',
        contentType: 'image/png',
        byteSize: 120,
        isImage: true,
        hasThumbnail: true,
        isCover: false,
        createdAt: '',
      }),
    );
    const pastedFile = new File([new Uint8Array([1, 2, 3])], 'paste.png', { type: 'image/png' });
    component['onMarkdownImagePaste'](pastedFile, 'description');
    fixture.detectChanges();
    expect(mockCollaborationService.uploadAttachment).toHaveBeenCalledWith(
      'b-1',
      'card-1',
      pastedFile,
    );
  });

  it('renders cross-board link badges, redacts restricted links cleanly, and preserves read-only view default', () => {
    const restrictedAndCrossCard: CardDetailDto = {
      ...mockCard,
      links: [
        {
          id: 'link-cross',
          otherCardId: 'card-remote',
          otherCardKey: 'SEC-9',
          otherCardTitle: 'Platform Rollout',
          otherCardStage: ColumnStages.Active,
          otherCardIsArchived: false,
          direction: CardLinkDirections.BlockedBy,
          createdAt: '2026-12-17T00:00:00Z',
          otherBoardId: 'b-remote',
          otherBoardTitle: 'Security Board',
          isRestricted: false,
        },
        {
          id: 'link-secret',
          otherCardId: 'card-secret',
          otherCardKey: 'RESTRICTED',
          otherCardTitle: 'Restricted item (no board access)',
          otherCardStage: ColumnStages.Active,
          otherCardIsArchived: false,
          direction: CardLinkDirections.Blocks,
          createdAt: '2026-12-17T00:00:00Z',
          otherBoardId: null,
          otherBoardTitle: 'Restricted project',
          isRestricted: true,
        },
      ],
    };

    fixture.componentRef.setInput('card', restrictedAndCrossCard);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[data-testid="card-view-mode"]')).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="cross-board-link-badge"]')?.textContent,
    ).toContain('Security Board');
    const restrictedEl = fixture.nativeElement.querySelector(
      '[data-testid="restricted-link-badge"]',
    );
    expect(restrictedEl?.textContent).toContain('RESTRICTED');

    const openSpy = vi.fn();
    component.openLinkedCard.subscribe(openSpy);
    component['onLinkCardClicked'](restrictedAndCrossCard.links[1]);
    expect(openSpy).not.toHaveBeenCalled();
  });

  it('syncs server-side assignee updates cleanly in Edit Mode when user has no unsaved local edits', () => {
    enterEditMode();
    expect(component['hasUnsavedDetails']()).toBe(false);

    // Server automation assigns alice when moving card to Done without user editing form fields
    fixture.componentRef.setInput('card', {
      ...mockCard,
      assignees: [{ userId: 'u-1', username: 'alice', email: 'alice@example.com' }],
      modifiedAt: '2026-12-28T00:00:00Z',
    });
    fixture.detectChanges();

    expect(component['hasUnsavedDetails']()).toBe(false);
    expect(component['remoteUpdatePending']()).toBe(false);
    expect(component['selectedAssigneeIds']()).toEqual(['u-1']);
    expect(
      fixture.nativeElement.querySelector('[data-testid="drawer-remote-update-banner"]'),
    ).toBeNull();
  });
});
