import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import {
  AutomationActionTypes,
  AutomationTriggerTypes,
  RecurrenceFrequencies,
} from '../../../core/models/automation.models';
import {
  BoardBackgroundTypes,
  BoardRoles,
  CardDensities,
  CardPriorities,
  ColumnStages,
  RecurrenceMonthlyDayTypes,
  RecurrenceMonthlyOrdinals,
  RecurrenceMonthlyPatterns,
  RecurrenceIntervalUnits,
} from '../../../core/models/board.models';
import { AutomationService } from '../../../core/services/automation/automation.service';
import { TemplateService } from '../../../core/services/template/template.service';
import {
  BoardAutomationDialogComponent,
  BoardAutomationDialogData,
} from './board-automation-dialog.component';

describe('BoardAutomationDialogComponent', () => {
  let fixture: ComponentFixture<BoardAutomationDialogComponent>;
  let component: BoardAutomationDialogComponent;
  const mockDialogRef = { close: vi.fn() };
  const mockSnackBar = { open: vi.fn() };

  const dialogData: BoardAutomationDialogData = {
    isOwner: true,
    canEdit: true,
    board: {
      id: 'b-1',
      title: 'Roadmap',
      description: null,
      keyPrefix: 'RDM',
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
      createdAt: '2026-12-17T00:00:00Z',
      modifiedAt: '2026-12-17T00:00:00Z',
      members: [],
      columns: [
        {
          id: 'col-1',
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
      labels: [],
      cards: [],
      customFields: [],
      savedViews: [],
    },
  };

  const mockTemplateService = {
    listCardTemplates: vi.fn(() => of([])),
    createCardTemplate: vi.fn(() =>
      of({
        id: 'ct-1',
        boardId: 'b-1',
        name: 'Standup',
        titlePattern: 'Standup {{date}}',
        descriptionMarkdown: null,
        priority: CardPriorities.Medium,
        storyPoints: null,
        coverColor: null,
        labelIds: [],
        checklists: [],
        createdAt: '2026-12-17T00:00:00Z',
        modifiedAt: '2026-12-17T00:00:00Z',
      }),
    ),
    instantiateCardTemplate: vi.fn(() => of({ id: 'c-1', cardKey: 'RDM-1', title: 'Standup' })),
    deleteCardTemplate: vi.fn(() => of(undefined)),
  };

  const mockAutomationService = {
    listRecurringRules: vi.fn(() => of([])),
    createRecurringRule: vi.fn(() => of({ id: 'r-1' })),
    runRecurringRuleNow: vi.fn(() => of({ id: 'c-2', cardKey: 'RDM-2', title: 'Rec' })),
    listAutomationRules: vi.fn(() => of([])),
    createAutomationRule: vi.fn(() => of({ id: 'a-1' })),
    listWebhooks: vi.fn(() => of([])),
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockTemplateService.listCardTemplates.mockClear();
    mockTemplateService.createCardTemplate.mockClear();

    await TestBed.configureTestingModule({
      imports: [BoardAutomationDialogComponent],
      providers: [
        { provide: TemplateService, useValue: mockTemplateService },
        { provide: AutomationService, useValue: mockAutomationService },
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MAT_DIALOG_DATA, useValue: dialogData },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardAutomationDialogComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('loads all tabs and creates a card template with checklist items', () => {
    expect(mockTemplateService.listCardTemplates).toHaveBeenCalledWith('b-1');
    expect(mockAutomationService.listRecurringRules).toHaveBeenCalledWith('b-1');
    expect(mockAutomationService.listAutomationRules).toHaveBeenCalledWith('b-1');
    expect(mockAutomationService.listWebhooks).toHaveBeenCalledWith('b-1');

    component.cardTemplateForm.patchValue({
      name: 'Standup',
      titlePattern: 'Standup {{date}}',
      priority: CardPriorities.Medium,
      checklistTitle: 'Prep',
      checklistItemsText: 'Check CI\nUpdate ticket',
    });
    component['createCardTemplate']();

    expect(mockTemplateService.createCardTemplate).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        name: 'Standup',
        checklists: [{ title: 'Prep', items: ['Check CI', 'Update ticket'] }],
      }),
    );
    expect(component['cardTemplates']()).toHaveLength(1);
  });

  it('supports AssignActorIfUnassigned automation action without requiring a specific user', () => {
    component.automationForm.patchValue({
      name: 'Auto-assign completer on Done',
      triggerType: AutomationTriggerTypes.CardMovedToStage,
      triggerStage: ColumnStages.Done,
      actionType: AutomationActionTypes.AssignActorIfUnassigned,
    });
    component['createAutomationRule']();

    expect(mockAutomationService.createAutomationRule).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        name: 'Auto-assign completer on Done',
        triggerType: AutomationTriggerTypes.CardMovedToStage,
        triggerStage: ColumnStages.Done,
        actionType: AutomationActionTypes.AssignActorIfUnassigned,
        actionUserId: null,
      }),
    );

    expect(
      component['describeAction']({
        id: 'a-1',
        boardId: 'b-1',
        name: 'Auto-assign completer on Done',
        isEnabled: true,
        triggerType: AutomationTriggerTypes.CardMovedToStage,
        triggerColumnId: null,
        triggerStage: ColumnStages.Done,
        actionType: AutomationActionTypes.AssignActorIfUnassigned,
        actionColumnId: null,
        actionLabelId: null,
        actionUserId: null,
        actionPriority: null,
        actionMessage: null,
        executionCount: 0,
        lastTriggeredAt: null,
        createdAt: '2026-12-17T00:00:00Z',
        modifiedAt: '2026-12-17T00:00:00Z',
      }),
    ).toBe('Assign Actor (if unassigned)');
  });

  it('creates and formats a monthly OrdinalWeekday recurring rule', () => {
    mockAutomationService.createRecurringRule.mockClear();
    component.recurringForm.patchValue({
      name: 'First Sunday Check',
      titlePattern: 'Monthly Check {{date}}',
      frequency: RecurrenceFrequencies.Monthly,
      monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
      monthlyOrdinal: RecurrenceMonthlyOrdinals.First,
      monthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
    });
    expect(component['recurringMonthlyPreview']()).toBe('Monthly on the 1st Sunday');

    component['createRecurringRule']();
    expect(mockAutomationService.createRecurringRule).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        name: 'First Sunday Check',
        frequency: RecurrenceFrequencies.Monthly,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
        monthlyOrdinal: RecurrenceMonthlyOrdinals.First,
        monthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
      }),
    );

    expect(
      component['describeFrequency']({
        id: 'r-1',
        boardId: 'b-1',
        name: 'First Sunday Check',
        titlePattern: 'Monthly Check {{date}}',
        descriptionMarkdown: null,
        priority: CardPriorities.Medium,
        targetColumnId: 'col-1',
        targetColumnTitle: 'To Do',
        targetSwimlaneId: null,
        cardTemplateId: null,
        sourceCardId: null,
        frequency: RecurrenceFrequencies.Monthly,
        intervalDays: 30,
        dayOfMonth: null,
        monthlyPattern: RecurrenceMonthlyPatterns.OrdinalWeekday,
        monthlyOrdinal: RecurrenceMonthlyOrdinals.First,
        monthlyDayType: RecurrenceMonthlyDayTypes.Sunday,
        nextRunAt: '2027-01-03T00:00:00Z',
        lastRunAt: null,
        isEnabled: true,
        createdAt: '2026-12-17T00:00:00Z',
        modifiedAt: '2026-12-17T00:00:00Z',
      }),
    ).toBe('Monthly on the 1st Sunday');
  });

  it('creates and formats Custom biweekly multi-weekday and Every weekday recurring rules', () => {
    mockAutomationService.createRecurringRule.mockClear();
    component.recurringForm.patchValue({
      name: 'Biweekly Tue/Thu Rule',
      titlePattern: 'Sync {{date}}',
      frequency: RecurrenceFrequencies.Custom,
      intervalUnit: RecurrenceIntervalUnits.Weeks,
      intervalValue: 2,
      daysOfWeek: 20, // Tue (4) + Thu (16)
    });
    expect(component['recurringMonthlyPreview']()).toBe('Every 2 weeks on Tue, Thu');

    component['createRecurringRule']();
    expect(mockAutomationService.createRecurringRule).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        name: 'Biweekly Tue/Thu Rule',
        frequency: RecurrenceFrequencies.Custom,
        intervalUnit: RecurrenceIntervalUnits.Weeks,
        intervalValue: 2,
        daysOfWeek: 20,
      }),
    );

    expect(
      component['describeFrequency']({
        id: 'r-2',
        boardId: 'b-1',
        name: 'Weekday Rule',
        titlePattern: 'Standup {{date}}',
        descriptionMarkdown: null,
        priority: CardPriorities.Medium,
        targetColumnId: 'col-1',
        targetColumnTitle: 'To Do',
        targetSwimlaneId: null,
        cardTemplateId: null,
        sourceCardId: null,
        frequency: RecurrenceFrequencies.Weekly,
        intervalDays: 7,
        intervalUnit: RecurrenceIntervalUnits.Weeks,
        intervalValue: 1,
        daysOfWeek: 62,
        nextRunAt: '2027-01-04T00:00:00Z',
        lastRunAt: null,
        isEnabled: true,
        createdAt: '2026-12-17T00:00:00Z',
        modifiedAt: '2026-12-17T00:00:00Z',
      }),
    ).toBe('Every weekday (Mon - Fri)');
  });
});
