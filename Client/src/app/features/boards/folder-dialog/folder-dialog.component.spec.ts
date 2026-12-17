import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { BoardService } from '../../../core/services/board/board.service';
import { FolderDialogComponent } from './folder-dialog.component';

describe('FolderDialogComponent', () => {
  let fixture: ComponentFixture<FolderDialogComponent>;
  let component: FolderDialogComponent;
  const mockDialogRef = { close: vi.fn() };
  const mockBoardService = {
    createFolder: vi.fn(),
    updateFolder: vi.fn(),
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockBoardService.createFolder.mockClear();

    await TestBed.configureTestingModule({
      imports: [FolderDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MAT_DIALOG_DATA, useValue: null },
        { provide: BoardService, useValue: mockBoardService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(FolderDialogComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('creates folder and closes dialog on submit', () => {
    const created = {
      id: 'f-1',
      name: 'Homelab',
      color: '#2563eb',
      sortOrder: 0,
      createdAt: '',
      modifiedAt: '',
    };
    mockBoardService.createFolder.mockReturnValue(of(created));

    const nameInput = fixture.nativeElement.querySelector(
      'input[formControlName="name"]',
    ) as HTMLInputElement;
    nameInput.value = 'Homelab';
    nameInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const submitBtn = fixture.nativeElement.querySelector(
      'button[type="submit"]',
    ) as HTMLButtonElement;
    submitBtn.click();

    expect(component).toBeTruthy();
    expect(mockBoardService.createFolder).toHaveBeenCalledWith({
      name: 'Homelab',
      color: '#2563eb',
    });
    expect(mockDialogRef.close).toHaveBeenCalledWith(created);
  });
});
