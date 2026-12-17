import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { BoardService } from '../../../core/services/board/board.service';
import { SwimlaneDialogComponent } from './swimlane-dialog.component';

describe('SwimlaneDialogComponent', () => {
  let fixture: ComponentFixture<SwimlaneDialogComponent>;
  const mockDialogRef = { close: vi.fn() };
  const mockBoardService = {
    createSwimlane: vi.fn(),
    updateSwimlane: vi.fn(),
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockBoardService.createSwimlane.mockClear();

    await TestBed.configureTestingModule({
      imports: [SwimlaneDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { boardId: 'b-1' } },
        { provide: BoardService, useValue: mockBoardService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(SwimlaneDialogComponent);
    fixture.detectChanges();
  });

  it('creates swimlane and closes dialog', () => {
    const created = {
      id: 's-1',
      boardId: 'b-1',
      title: 'Backend',
      position: 'V',
      color: '#6366f1',
      isCollapsed: false,
      isArchived: false,
      archivedAt: null,
    };
    mockBoardService.createSwimlane.mockReturnValue(of(created));

    const input = fixture.nativeElement.querySelector(
      'input[formControlName="title"]',
    ) as HTMLInputElement;
    input.value = 'Backend';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();

    expect(mockBoardService.createSwimlane).toHaveBeenCalledWith('b-1', {
      title: 'Backend',
      color: '#6366f1',
    });
    expect(mockDialogRef.close).toHaveBeenCalledWith(created);
  });
});
