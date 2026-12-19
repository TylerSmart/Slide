import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { BoardService } from '../../../core/services/board/board.service';
import { LabelManagerDialogComponent } from './label-manager-dialog.component';

describe('LabelManagerDialogComponent', () => {
  let fixture: ComponentFixture<LabelManagerDialogComponent>;
  const mockDialogRef = { close: vi.fn() };
  const mockDialog = { open: vi.fn() };
  const mockBoardService = {
    createLabel: vi.fn(),
    updateLabel: vi.fn(),
    deleteLabel: vi.fn(),
    reorderLabels: vi.fn(),
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockBoardService.createLabel.mockClear();
    mockBoardService.reorderLabels.mockClear();

    await TestBed.configureTestingModule({
      imports: [LabelManagerDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MatDialog, useValue: mockDialog },
        {
          provide: MAT_DIALOG_DATA,
          useValue: {
            boardId: 'b-1',
            labels: [{ id: 'l-1', boardId: 'b-1', name: 'Bug', color: '#dc2626' }],
            canEdit: true,
          },
        },
        { provide: BoardService, useValue: mockBoardService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(LabelManagerDialogComponent);
    fixture.detectChanges();
  });

  it('adds a new label and renders it in the list', () => {
    mockBoardService.createLabel.mockReturnValue(
      of({ id: 'l-2', boardId: 'b-1', name: 'Security', color: '#2563eb' }),
    );

    const input = fixture.nativeElement.querySelector(
      'input[formControlName="name"]',
    ) as HTMLInputElement;
    input.value = 'Security';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(mockBoardService.createLabel).toHaveBeenCalledWith('b-1', {
      name: 'Security',
      color: '#2563eb',
    });
    expect(fixture.nativeElement.textContent).toContain('Security');
  });

  it('reorders labels with Move Up/Down buttons and persists via reorderLabels', () => {
    const label1 = { id: 'l-1', boardId: 'b-1', name: 'Bug', color: '#dc2626', position: 0 };
    const label2 = { id: 'l-2', boardId: 'b-1', name: 'Feature', color: '#2563eb', position: 1 };
    const comp = fixture.componentInstance;
    comp['labels'].set([label1, label2]);
    fixture.detectChanges();

    mockBoardService.reorderLabels.mockReturnValue(of([label2, label1]));
    const downBtns = fixture.nativeElement.querySelectorAll(
      '[data-testid="label-move-down-btn"]',
    ) as NodeListOf<HTMLButtonElement>;
    expect(downBtns.length).toBe(2);
    downBtns[0].click();
    fixture.detectChanges();

    expect(mockBoardService.reorderLabels).toHaveBeenCalledWith('b-1', {
      labelIds: ['l-2', 'l-1'],
    });
    expect(comp['labels']().map((l) => l.id)).toEqual(['l-2', 'l-1']);
  });
});
