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
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockBoardService.createLabel.mockClear();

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
});
