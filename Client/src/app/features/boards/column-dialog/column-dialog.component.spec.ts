import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { ColumnStages } from '../../../core/models/board.models';
import { BoardService } from '../../../core/services/board/board.service';
import { ColumnDialogComponent } from './column-dialog.component';

describe('ColumnDialogComponent', () => {
  let fixture: ComponentFixture<ColumnDialogComponent>;
  let component: ColumnDialogComponent;
  const mockDialogRef = { close: vi.fn() };
  const mockBoardService = {
    createColumn: vi.fn(),
    updateColumn: vi.fn(),
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockBoardService.createColumn.mockClear();

    await TestBed.configureTestingModule({
      imports: [ColumnDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { boardId: 'b-1' } },
        { provide: BoardService, useValue: mockBoardService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ColumnDialogComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('creates column with WIP settings and closes dialog', () => {
    const created = {
      id: 'col-1',
      boardId: 'b-1',
      title: 'Review',
      position: 'V',
      color: '#2563eb',
      icon: null,
      wipLimit: 2,
      enforceWipLimit: false,
      stage: ColumnStages.Active,
      isCollapsed: false,
      isArchived: false,
      archivedAt: null,
    };
    mockBoardService.createColumn.mockReturnValue(of(created));

    const titleInput = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    titleInput.value = 'Review';
    titleInput.dispatchEvent(new Event('input'));

    const wipInput = fixture.nativeElement.querySelector(
      'input[formControlName="wipLimit"]',
    ) as HTMLInputElement;
    wipInput.value = '2';
    wipInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(component).toBeTruthy();
    expect(mockBoardService.createColumn).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({ title: 'Review', wipLimit: 2, enforceWipLimit: false }),
    );
    expect(mockDialogRef.close).toHaveBeenCalledWith(created);
  });
});
