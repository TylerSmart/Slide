import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { BoardBackgroundTypes, BoardRoles, CardDensities } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import {
  DEFAULT_BOARD_FEATURES,
  MINIMAL_CHORES_FEATURES,
  SIMPLE_TASKS_FEATURES,
} from '../../../core/utils/board-features';
import { BoardDialogComponent } from './board-dialog.component';

describe('BoardDialogComponent', () => {
  let fixture: ComponentFixture<BoardDialogComponent>;
  let component: BoardDialogComponent;
  const mockDialogRef = { close: vi.fn() };
  const mockBoardService = {
    createBoard: vi.fn(),
    updateBoard: vi.fn(),
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockBoardService.createBoard.mockClear();

    await TestBed.configureTestingModule({
      imports: [BoardDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { folders: [] } },
        { provide: BoardService, useValue: mockBoardService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardDialogComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('creates a board with uppercase key prefix and closes dialog', () => {
    const createdBoard = {
      id: 'b-1',
      title: 'Sprint Board',
      description: null,
      keyPrefix: 'SPR',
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
      members: [],
      columns: [],
      swimlanes: [],
      labels: [],
      cards: [],
    };
    mockBoardService.createBoard.mockReturnValue(of(createdBoard));

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'Sprint Board';
    titleInput.dispatchEvent(new Event('input'));

    const prefixInput = fixture.nativeElement.querySelector(
      'input[formControlName="keyPrefix"]',
    ) as HTMLInputElement;
    prefixInput.value = 'spr';
    prefixInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const submitBtn = fixture.nativeElement.querySelector(
      'button[type="submit"]',
    ) as HTMLButtonElement;
    submitBtn.click();

    expect(component).toBeTruthy();
    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'Sprint Board',
        keyPrefix: 'SPR',
        createDefaultColumns: true,
      }),
    );
    expect(mockDialogRef.close).toHaveBeenCalledWith(createdBoard);
  });

  it('applies Household Chores and Simple Tasks presets and submits featureSettings', () => {
    mockBoardService.createBoard.mockReturnValue(of({ id: 'b-chores' }));

    (
      fixture.nativeElement.querySelector('[data-testid="preset-chores"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(component['featureSettings']()).toEqual(MINIMAL_CHORES_FEATURES);

    (
      fixture.nativeElement.querySelector('[data-testid="preset-simple"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(component['featureSettings']()).toEqual(SIMPLE_TASKS_FEATURES);

    (
      fixture.nativeElement.querySelector('[data-testid="preset-full"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(component['featureSettings']()).toEqual(DEFAULT_BOARD_FEATURES);

    (
      fixture.nativeElement.querySelector('[data-testid="preset-chores"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'Home Chores';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'Home Chores',
        featureSettings: MINIMAL_CHORES_FEATURES,
      }),
    );
  });

  it('configures promptForResolutionOnDone and custom resolution options in featureSettings', () => {
    mockBoardService.createBoard.mockReturnValue(of({ id: 'b-res' }));

    expect(
      fixture.nativeElement.querySelector('[data-testid="board-resolution-settings"]'),
    ).toBeTruthy();

    const toggleInput = fixture.nativeElement.querySelector(
      '[data-testid="feature-toggle-promptForResolutionOnDone"] input',
    ) as HTMLInputElement;
    toggleInput.click();
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="board-resolution-settings"]'),
    ).toBeNull();

    toggleInput.click();
    fixture.detectChanges();

    expect(
      fixture.nativeElement.querySelector('[data-testid="board-resolution-settings"]'),
    ).toBeTruthy();

    const optInput = fixture.nativeElement.querySelector(
      '[data-testid="resolution-option-input"]',
    ) as HTMLInputElement;
    optInput.value = 'Fixed in Upstream';
    optInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="resolution-option-add-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const chips = fixture.nativeElement.querySelectorAll('[data-testid="resolution-option-chip"]');
    expect(
      Array.from(chips).some((c) => (c as HTMLElement).textContent?.includes('Fixed in Upstream')),
    ).toBe(true);

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'Bug Board';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'Bug Board',
        featureSettings: expect.objectContaining({
          promptForResolutionOnDone: true,
          initialColumnCardLimit: 15,
          resolutionOptions: expect.arrayContaining([
            'Completed',
            'Duplicate',
            'Fixed in Upstream',
          ]),
        }),
      }),
    );
  });

  it('submits updated initialColumnCardLimit from Project Settings selector', () => {
    mockBoardService.createBoard.mockReturnValue(of({ id: 'b-lim' }));

    expect(
      fixture.nativeElement.querySelector('[data-testid="initial-column-card-limit-select"]'),
    ).toBeTruthy();

    component['setInitialColumnLimit'](5);
    fixture.detectChanges();

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'High Volume Board';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'High Volume Board',
        featureSettings: expect.objectContaining({
          initialColumnCardLimit: 5,
        }),
      }),
    );
  });

  it('submits updated doneCardRetentionDays from Project Settings selector', () => {
    mockBoardService.createBoard.mockReturnValue(of({ id: 'b-ret' }));

    expect(
      fixture.nativeElement.querySelector('[data-testid="done-card-retention-select"]'),
    ).toBeTruthy();

    component['setDoneCardRetentionDays'](14);
    fixture.detectChanges();

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'Retention Board';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'Retention Board',
        featureSettings: expect.objectContaining({
          doneCardRetentionDays: 14,
        }),
      }),
    );
  });

  it('defaults project time zone to browser zone and submits updated timeZoneId', () => {
    mockBoardService.createBoard.mockReturnValue(of({ id: 'b-tz' }));

    expect(
      fixture.nativeElement.querySelector('[data-testid="board-timezone-select"]'),
    ).toBeTruthy();

    component['form'].controls.title.setValue('Denver Chores');
    component['form'].controls.timeZoneId.setValue('America/Denver');
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'Denver Chores',
        timeZoneId: 'America/Denver',
      }),
    );
  });

  it('configures default board card sort field and direction and resets when disabled', () => {
    mockBoardService.createBoard.mockReturnValue(of({ id: 'b-sort' }));

    expect(
      fixture.nativeElement.querySelector('[data-testid="default-card-sort-field-select"]'),
    ).toBeTruthy();
    expect(
      fixture.nativeElement.querySelector('[data-testid="default-card-sort-direction-select"]'),
    ).toBeNull();

    component['setDefaultSortField']('dueDate');
    fixture.detectChanges();
    expect(component['currentDefaultSortDirection']()).toBe('asc');
    expect(
      fixture.nativeElement.querySelector('[data-testid="default-card-sort-direction-select"]'),
    ).toBeTruthy();

    component['setDefaultSortDirection']('desc');
    fixture.detectChanges();

    // Disabling the dates feature clears dueDate default sort automatically
    component['toggleFeature']('dates', false);
    fixture.detectChanges();
    expect(component['currentDefaultSortField']()).toBe('manual');

    component['setDefaultSortField']('createdAt');
    component['setDefaultSortDirection']('asc');
    fixture.detectChanges();

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'Sorted Project';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'Sorted Project',
        featureSettings: expect.objectContaining({
          dates: false,
          defaultCardSortField: 'createdAt',
          defaultCardSortDirection: 'asc',
        }),
      }),
    );
  });

  it('configures default view for everyone and resets when disabled', () => {
    expect(
      fixture.nativeElement.querySelector('[data-testid="default-view-mode-select"]'),
    ).toBeTruthy();

    component['setDefaultViewMode']('calendar');
    fixture.detectChanges();
    expect(component['currentDefaultViewMode']()).toBe('calendar');

    component['toggleFeature']('calendarView', false);
    fixture.detectChanges();
    expect(component['currentDefaultViewMode']()).toBe('board');

    component['setDefaultViewMode']('list');
    mockBoardService.createBoard.mockReturnValue(of({ id: 'b-list' }));

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'List Default Project';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'List Default Project',
        featureSettings: expect.objectContaining({
          calendarView: false,
          defaultViewMode: 'list',
        }),
      }),
    );
  });

  it('toggles includeUnassignedInFocus via checkbox and presets', () => {
    mockBoardService.createBoard.mockReturnValue(of({ id: 'b-focus' }));

    const checkbox = () =>
      fixture.nativeElement.querySelector(
        '[data-testid="feature-toggle-includeUnassignedInFocus"] input',
      ) as HTMLInputElement;

    expect(checkbox()).toBeTruthy();
    expect(checkbox().checked).toBe(false);

    (
      fixture.nativeElement.querySelector('[data-testid="preset-chores"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(checkbox().checked).toBe(true);

    (
      fixture.nativeElement.querySelector('[data-testid="preset-simple"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(checkbox().checked).toBe(false);

    (
      fixture.nativeElement.querySelector('[data-testid="preset-chores"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(checkbox().checked).toBe(true);

    (
      fixture.nativeElement.querySelector('[data-testid="preset-full"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(checkbox().checked).toBe(false);

    checkbox().click();
    fixture.detectChanges();
    expect(checkbox().checked).toBe(true);

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'Shared Focus Project';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'Shared Focus Project',
        featureSettings: expect.objectContaining({
          includeUnassignedInFocus: true,
        }),
      }),
    );
  });

  it('toggles timelineView via checkbox and presets and resets timeline default view when disabled', () => {
    mockBoardService.createBoard.mockReturnValue(of({ id: 'b-no-tl' }));

    const checkbox = () =>
      fixture.nativeElement.querySelector(
        '[data-testid="feature-toggle-timelineView"] input',
      ) as HTMLInputElement;

    expect(checkbox()).toBeTruthy();
    expect(checkbox().checked).toBe(true);

    component['setDefaultViewMode']('timeline');
    fixture.detectChanges();
    expect(component['currentDefaultViewMode']()).toBe('timeline');

    (
      fixture.nativeElement.querySelector('[data-testid="preset-chores"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(checkbox().checked).toBe(false);

    (
      fixture.nativeElement.querySelector('[data-testid="preset-full"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(checkbox().checked).toBe(true);

    component['setDefaultViewMode']('timeline');
    fixture.detectChanges();
    expect(component['currentDefaultViewMode']()).toBe('timeline');

    checkbox().click();
    fixture.detectChanges();
    expect(checkbox().checked).toBe(false);
    expect(component['currentDefaultViewMode']()).toBe('board');

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'No Timeline Project';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createBoard).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'No Timeline Project',
        featureSettings: expect.objectContaining({
          timelineView: false,
          defaultViewMode: null,
        }),
      }),
    );
  });
});
