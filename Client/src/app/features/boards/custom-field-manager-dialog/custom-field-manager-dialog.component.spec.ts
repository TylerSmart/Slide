import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { CustomFieldTypes } from '../../../core/models/board.models';
import { CustomFieldService } from '../../../core/services/custom-field/custom-field.service';
import { CustomFieldManagerDialogComponent } from './custom-field-manager-dialog.component';

describe('CustomFieldManagerDialogComponent', () => {
  let fixture: ComponentFixture<CustomFieldManagerDialogComponent>;
  const mockCustomFieldService = {
    createField: vi.fn().mockReturnValue(
      of({
        id: 'cf-1',
        boardId: 'b-1',
        name: 'Customer',
        fieldType: CustomFieldTypes.Text,
        options: [],
        showOnCardFace: true,
        position: 'V',
        createdAt: '',
        modifiedAt: '',
      }),
    ),
    updateField: vi.fn(),
    deleteField: vi.fn(),
  };

  beforeEach(async () => {
    mockCustomFieldService.createField.mockClear();
    await TestBed.configureTestingModule({
      imports: [CustomFieldManagerDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: { close: vi.fn() } },
        { provide: MatDialog, useValue: { open: vi.fn() } },
        {
          provide: MAT_DIALOG_DATA,
          useValue: { boardId: 'b-1', customFields: [], canEdit: true },
        },
        { provide: CustomFieldService, useValue: mockCustomFieldService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CustomFieldManagerDialogComponent);
    fixture.detectChanges();
  });

  it('creates a new custom field when submitted', () => {
    const input = fixture.nativeElement.querySelector(
      '[data-testid="cf-name-input"]',
    ) as HTMLInputElement;
    input.value = 'Customer';
    input.dispatchEvent(new Event('input'));

    const btn = fixture.nativeElement.querySelector(
      '[data-testid="cf-submit-btn"]',
    ) as HTMLButtonElement;
    btn.click();
    fixture.detectChanges();

    expect(mockCustomFieldService.createField).toHaveBeenCalledWith(
      'b-1',
      expect.objectContaining({ name: 'Customer', fieldType: CustomFieldTypes.Text }),
    );
    expect(fixture.nativeElement.textContent).toContain('Customer');
  });
});
