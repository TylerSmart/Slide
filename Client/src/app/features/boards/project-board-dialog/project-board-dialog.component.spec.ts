import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { ColumnStages, ProjectBoardDto, WorkItemTypeDto } from '../../../core/models/board.models';
import { ProjectWorkflowService } from '../../../core/services/project-workflow/project-workflow.service';
import { ProjectBoardDialogComponent } from './project-board-dialog.component';

describe('ProjectBoardDialogComponent', () => {
  let fixture: ComponentFixture<ProjectBoardDialogComponent>;
  const mockDialogRef = { close: vi.fn() };
  const mockWorkflowService = {
    createSubBoard: vi.fn(),
    updateSubBoard: vi.fn(),
    deleteSubBoard: vi.fn(),
  };

  const statuses = [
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
  ];

  const types: WorkItemTypeDto[] = [
    {
      id: 'wit-bug',
      boardId: 'b-1',
      name: 'Bug',
      icon: 'bug_report',
      color: '#dc2626',
      description: null,
      hierarchyLevel: 0,
      isDefault: false,
      position: 'W',
      allowedStatusIds: [],
    },
  ];

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockWorkflowService.createSubBoard.mockClear();

    await TestBed.configureTestingModule({
      imports: [ProjectBoardDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: mockDialogRef },
        {
          provide: MAT_DIALOG_DATA,
          useValue: {
            boardId: 'b-1',
            statuses,
            workItemTypes: types,
          },
        },
        { provide: ProjectWorkflowService, useValue: mockWorkflowService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ProjectBoardDialogComponent);
    fixture.detectChanges();
  });

  it('creates a specialized board scoped to Bug with mapped columns', () => {
    const created: ProjectBoardDto = {
      id: 'pb-1',
      boardId: 'b-1',
      name: 'Bug Triage',
      description: null,
      icon: 'view_kanban',
      isDefault: false,
      position: 'W',
      filteredWorkItemTypeIds: ['wit-bug'],
      columns: [],
    };
    mockWorkflowService.createSubBoard.mockReturnValue(of(created));

    const nameInput = fixture.nativeElement.querySelector(
      '[data-testid="sub-board-name-input"]',
    ) as HTMLInputElement;
    nameInput.value = 'Bug Triage';
    nameInput.dispatchEvent(new Event('input'));

    const bugChip = fixture.nativeElement.querySelector(
      '[data-testid="sub-board-type-chip"][data-type-name="Bug"]',
    ) as HTMLElement;
    (bugChip.querySelector<HTMLButtonElement>('button') ?? bugChip).click();
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector('[data-testid="sub-board-save-btn"]') as HTMLButtonElement
    ).click();

    expect(mockWorkflowService.createSubBoard).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        name: 'Bug Triage',
        filteredWorkItemTypeIds: ['wit-bug'],
        columns: [
          expect.objectContaining({
            title: 'Backlog',
            mappedStatusIds: ['c-1'],
          }),
        ],
      }),
    );
    expect(mockDialogRef.close).toHaveBeenCalledWith({ board: created });
  });

  it('auto-matches columns to allowed statuses when scoping a new board to a restricted type', async () => {
    await TestBed.resetTestingModule()
      .configureTestingModule({
        imports: [ProjectBoardDialogComponent],
        providers: [
          { provide: MatDialogRef, useValue: mockDialogRef },
          {
            provide: MAT_DIALOG_DATA,
            useValue: {
              boardId: 'b-1',
              statuses: [
                ...statuses,
                { ...statuses[0], id: 'c-2', title: 'To Do', position: 'W' },
                { ...statuses[0], id: 'c-3', title: 'Done', position: 'X' },
              ],
              workItemTypes: [
                {
                  id: 'wit-epic',
                  boardId: 'b-1',
                  name: 'Epic',
                  icon: 'bolt',
                  color: '#9333ea',
                  description: null,
                  hierarchyLevel: 2,
                  isDefault: false,
                  position: '7',
                  allowedStatusIds: ['c-1', 'c-3'],
                },
                types[0],
              ],
            },
          },
          { provide: ProjectWorkflowService, useValue: mockWorkflowService },
        ],
      })
      .compileComponents();

    const scopedFixture = TestBed.createComponent(ProjectBoardDialogComponent);
    scopedFixture.detectChanges();

    expect(
      scopedFixture.nativeElement.querySelectorAll('[data-testid="sub-board-column-row"]').length,
    ).toBe(3);

    const epicChip = scopedFixture.nativeElement.querySelector(
      '[data-testid="sub-board-type-chip"][data-type-name="Epic"]',
    ) as HTMLElement;
    (epicChip.querySelector<HTMLButtonElement>('button') ?? epicChip).click();
    scopedFixture.detectChanges();

    const colTitles = Array.from(
      scopedFixture.nativeElement.querySelectorAll('[data-testid="sub-board-col-title-input"]'),
    ).map((el) => (el as HTMLInputElement).value);
    expect(colTitles).toEqual(['Backlog', 'Done']);
  });
});
