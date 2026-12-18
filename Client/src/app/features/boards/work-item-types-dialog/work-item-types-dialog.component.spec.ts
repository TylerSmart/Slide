import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { ColumnStages, WorkItemTypeDto } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { ProjectWorkflowService } from '../../../core/services/project-workflow/project-workflow.service';
import { WorkItemTypesDialogComponent } from './work-item-types-dialog.component';

describe('WorkItemTypesDialogComponent', () => {
  let fixture: ComponentFixture<WorkItemTypesDialogComponent>;
  const mockDialogRef = { close: vi.fn() };
  const mockWorkflowService = {
    createWorkItemType: vi.fn(),
    updateWorkItemType: vi.fn(),
    deleteWorkItemType: vi.fn(),
  };
  const mockBoardService = {
    createColumn: vi.fn(),
    updateColumn: vi.fn(),
    moveColumn: vi.fn(),
    archiveColumn: vi.fn(),
  };

  const sampleTypes: WorkItemTypeDto[] = [
    {
      id: 'wit-task',
      boardId: 'b-1',
      name: 'Task',
      icon: 'check_box',
      color: '#2563eb',
      description: null,
      hierarchyLevel: 0,
      isDefault: true,
      position: 'V',
      allowedStatusIds: [],
    },
  ];

  const sampleColumns = [
    {
      id: 'c-1',
      boardId: 'b-1',
      title: 'Backlog',
      position: 'V',
      color: null,
      icon: null,
      wipLimit: null,
      enforceWipLimit: false,
      stage: ColumnStages.Backlog,
      isCollapsed: false,
      isArchived: false,
      archivedAt: null,
    },
    {
      id: 'c-2',
      boardId: 'b-1',
      title: 'Done',
      position: 'W',
      color: null,
      icon: null,
      wipLimit: null,
      enforceWipLimit: false,
      stage: ColumnStages.Done,
      isCollapsed: false,
      isArchived: false,
      archivedAt: null,
    },
  ];

  beforeEach(async () => {
    mockWorkflowService.createWorkItemType.mockClear();
    mockBoardService.createColumn.mockClear();
    mockBoardService.updateColumn.mockClear();
    mockBoardService.moveColumn.mockClear();
    mockBoardService.archiveColumn.mockClear();

    await TestBed.configureTestingModule({
      imports: [WorkItemTypesDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: mockDialogRef },
        {
          provide: MAT_DIALOG_DATA,
          useValue: {
            boardId: 'b-1',
            columns: sampleColumns,
            types: sampleTypes,
            canManageTypes: true,
          },
        },
        { provide: ProjectWorkflowService, useValue: mockWorkflowService },
        { provide: BoardService, useValue: mockBoardService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(WorkItemTypesDialogComponent);
    fixture.detectChanges();
  });

  it('creates a restricted custom work item type when subset of statuses is selected', () => {
    const created: WorkItemTypeDto = {
      id: 'wit-inc',
      boardId: 'b-1',
      name: 'Incident',
      icon: 'rocket_launch',
      color: '#0891b2',
      description: null,
      hierarchyLevel: 0,
      isDefault: false,
      position: 'W',
      allowedStatusIds: ['c-2'],
    };
    mockWorkflowService.createWorkItemType.mockReturnValue(of(created));

    (
      fixture.nativeElement.querySelector('[data-testid="wit-new-btn"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const nameInput = fixture.nativeElement.querySelector(
      '[data-testid="wit-name-input"]',
    ) as HTMLInputElement;
    nameInput.value = 'Incident';
    nameInput.dispatchEvent(new Event('input'));

    const backlogCheckbox = fixture.nativeElement.querySelector(
      '[data-testid="wit-status-checkbox"][data-status-title="Backlog"] input',
    ) as HTMLInputElement;
    backlogCheckbox.click();
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector('[data-testid="wit-save-btn"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(mockWorkflowService.createWorkItemType).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        name: 'Incident',
        allowedStatusIds: ['c-2'],
      }),
    );
  });

  it('renames and reorders workflow statuses in the Workflow Statuses tab', async () => {
    const renamed = { ...sampleColumns[0], title: 'Active' };
    const reordered = { ...renamed, position: 'X' };
    mockBoardService.updateColumn.mockReturnValue(of(renamed));
    mockBoardService.moveColumn.mockReturnValue(of(reordered));

    fixture.componentInstance['activeTab'].set('statuses');
    fixture.detectChanges();
    await fixture.whenStable();

    const editBtn = fixture.nativeElement.querySelector(
      '[data-testid="wit-status-edit-btn"]',
    ) as HTMLButtonElement;
    editBtn.click();
    fixture.detectChanges();

    const titleInput = fixture.nativeElement.querySelector(
      '[data-testid="wit-edit-status-title-input"]',
    ) as HTMLInputElement;
    titleInput.value = 'Active';
    titleInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="wit-save-status-btn"]',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(mockBoardService.updateColumn).toHaveBeenCalledWith(
      'b-1',
      'c-1',
      expect.objectContaining({ title: 'Active' }),
    );
    expect(fixture.nativeElement.textContent).toContain('Active');

    const downBtn = fixture.nativeElement.querySelector(
      '[data-testid="wit-status-down-btn"]',
    ) as HTMLButtonElement;
    downBtn.click();
    fixture.detectChanges();

    expect(mockBoardService.moveColumn).toHaveBeenCalledWith('b-1', 'c-1', {
      beforeColumnId: 'c-2',
    });
  });
});
