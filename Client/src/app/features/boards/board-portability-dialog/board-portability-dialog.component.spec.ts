import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import {
  BoardBackgroundTypes,
  BoardRoles,
  CardDensities,
  ColumnStages,
} from '../../../core/models/board.models';
import { PortabilityService } from '../../../core/services/portability/portability.service';
import {
  BoardPortabilityDialogComponent,
  BoardPortabilityDialogData,
} from './board-portability-dialog.component';

describe('BoardPortabilityDialogComponent', () => {
  let fixture: ComponentFixture<BoardPortabilityDialogComponent>;
  let component: BoardPortabilityDialogComponent;
  const mockDialogRef = { close: vi.fn() };
  const mockSnackBar = { open: vi.fn() };

  const dialogData: BoardPortabilityDialogData = {
    canEdit: true,
    board: {
      id: 'b-1',
      title: 'Portable Board',
      description: null,
      keyPrefix: 'PRT',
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
      labels: [],
      cards: [],
      customFields: [],
      savedViews: [],
    },
  };

  const mockPortabilityService = {
    exportBoardZip: vi.fn(() => of(new Blob(['zip']))),
    exportBoardJson: vi.fn(() => of(new Blob(['{}']))),
    exportBoardCsv: vi.fn(() => of(new Blob(['Title']))),
    exportBoardMarkdown: vi.fn(() => of(new Blob(['# MD']))),
    importBoardCsv: vi.fn(() =>
      of({
        importedCardCount: 1,
        createdColumnCount: 1,
        createdLabelCount: 0,
        skippedRowCount: 0,
        warnings: [],
      }),
    ),
  };

  beforeEach(async () => {
    mockPortabilityService.importBoardCsv.mockClear();
    await TestBed.configureTestingModule({
      imports: [BoardPortabilityDialogComponent],
      providers: [
        { provide: PortabilityService, useValue: mockPortabilityService },
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MAT_DIALOG_DATA, useValue: dialogData },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardPortabilityDialogComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('auto-maps CSV headers and submits bulk CSV import', () => {
    component['onCsvInput']('Title,Column,Points,Labels\nShip CLI,Done,5,Core');
    expect(component['csvHeaders']()).toEqual(['Title', 'Column', 'Points', 'Labels']);
    expect(component.csvForm.controls.titleColumn.value).toBe('Title');
    expect(component.csvForm.controls.columnNameColumn.value).toBe('Column');

    component['submitCsvImport']();
    expect(mockPortabilityService.importBoardCsv).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({
        mapping: expect.objectContaining({ titleColumn: 'Title', columnNameColumn: 'Column' }),
      }),
    );
    expect(component['mutated']()).toBe(true);
  });
});
