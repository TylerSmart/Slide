import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import {
  MAT_DIALOG_DATA,
  MatDialog,
  MatDialogActions,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
} from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { apiErrorMessage } from '../../../core/api/api-error';
import {
  BoardCustomFieldDto,
  CustomFieldType,
  CustomFieldTypes,
} from '../../../core/models/board.models';
import { CustomFieldService } from '../../../core/services/custom-field/custom-field.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';

export interface CustomFieldManagerDialogData {
  readonly boardId: string;
  readonly customFields: readonly BoardCustomFieldDto[];
  readonly canEdit: boolean;
}

const FIELD_TYPE_LABELS: Record<CustomFieldType, string> = {
  0: 'Text',
  1: 'Number',
  2: 'Dropdown',
  3: 'Date',
  4: 'Checkbox',
  5: 'URL',
};

@Component({
  selector: 'app-custom-field-manager-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogTitle,
    MatDialogContent,
    MatDialogActions,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
  ],
  templateUrl: './custom-field-manager-dialog.component.html',
  styleUrl: './custom-field-manager-dialog.component.scss',
})
export class CustomFieldManagerDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly customFieldService = inject(CustomFieldService);
  private readonly dialog = inject(MatDialog);
  protected readonly dialogRef = inject(MatDialogRef<CustomFieldManagerDialogComponent>);
  protected readonly data = inject<CustomFieldManagerDialogData>(MAT_DIALOG_DATA);

  protected readonly fieldTypes: readonly { value: CustomFieldType; label: string }[] = [
    { value: CustomFieldTypes.Text, label: 'Text' },
    { value: CustomFieldTypes.Number, label: 'Number' },
    { value: CustomFieldTypes.Dropdown, label: 'Dropdown' },
    { value: CustomFieldTypes.Date, label: 'Date' },
    { value: CustomFieldTypes.Checkbox, label: 'Checkbox' },
    { value: CustomFieldTypes.Url, label: 'URL' },
  ];

  protected readonly customFieldTypeConstants = CustomFieldTypes;
  protected readonly fields = signal<BoardCustomFieldDto[]>([...this.data.customFields]);
  protected readonly editingFieldId = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly changed = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(80)]],
    fieldType: [CustomFieldTypes.Text],
    optionsText: [''],
    showOnCardFace: [false],
  });

  protected readonly isDropdownSelected = computed(
    () => this.selectedFieldType() === CustomFieldTypes.Dropdown,
  );
  protected readonly selectedFieldType = signal<CustomFieldType>(CustomFieldTypes.Text);

  constructor() {
    this.form.controls.fieldType.valueChanges.subscribe((value) => {
      this.selectedFieldType.set(value);
    });
  }

  protected fieldTypeLabel(type: CustomFieldType): string {
    return FIELD_TYPE_LABELS[type] ?? 'Text';
  }

  protected startEdit(field: BoardCustomFieldDto): void {
    this.editingFieldId.set(field.id);
    this.selectedFieldType.set(field.fieldType);
    this.form.setValue({
      name: field.name,
      fieldType: field.fieldType,
      optionsText: field.options.join(', '),
      showOnCardFace: field.showOnCardFace,
    });
    this.form.controls.fieldType.disable({ emitEvent: false });
    this.errorMessage.set(null);
  }

  protected cancelEdit(): void {
    this.editingFieldId.set(null);
    this.selectedFieldType.set(CustomFieldTypes.Text);
    this.form.enable({ emitEvent: false });
    this.form.reset({
      name: '',
      fieldType: CustomFieldTypes.Text,
      optionsText: '',
      showOnCardFace: false,
    });
    this.errorMessage.set(null);
  }

  protected submit(): void {
    if (!this.data.canEdit || this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const editingId = this.editingFieldId();
    const parsedOptions = raw.optionsText
      .split(/[\n,]/)
      .map((s) => s.trim())
      .filter((s) => s.length > 0);

    this.busy.set(true);
    this.errorMessage.set(null);

    if (editingId) {
      this.customFieldService
        .updateField(this.data.boardId, editingId, {
          name: raw.name.trim(),
          options:
            this.selectedFieldType() === CustomFieldTypes.Dropdown ? parsedOptions : undefined,
          showOnCardFace: raw.showOnCardFace,
        })
        .subscribe({
          next: (updated) => {
            this.fields.update((items) => items.map((f) => (f.id === updated.id ? updated : f)));
            this.changed.set(true);
            this.busy.set(false);
            this.cancelEdit();
          },
          error: (err) => {
            this.busy.set(false);
            this.errorMessage.set(apiErrorMessage(err, 'Unable to update custom field.'));
          },
        });
      return;
    }

    this.customFieldService
      .createField(this.data.boardId, {
        name: raw.name.trim(),
        fieldType: raw.fieldType,
        options: raw.fieldType === CustomFieldTypes.Dropdown ? parsedOptions : undefined,
        showOnCardFace: raw.showOnCardFace,
      })
      .subscribe({
        next: (created) => {
          this.fields.update((items) => [...items, created]);
          this.changed.set(true);
          this.busy.set(false);
          this.cancelEdit();
        },
        error: (err) => {
          this.busy.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to create custom field.'));
        },
      });
  }

  protected deleteField(field: BoardCustomFieldDto): void {
    if (!this.data.canEdit || this.busy()) {
      return;
    }

    const confirmRef = this.dialog.open(ConfirmDialogComponent, {
      width: '400px',
      data: {
        title: `Delete "${field.name}"?`,
        message: 'Remove this custom field and all of its stored card values on this board?',
        confirmText: 'Delete Field',
        isDestructive: true,
      },
    });

    confirmRef.afterClosed().subscribe((confirmed) => {
      if (!confirmed) {
        return;
      }

      this.busy.set(true);
      this.customFieldService.deleteField(this.data.boardId, field.id).subscribe({
        next: () => {
          this.fields.update((items) => items.filter((f) => f.id !== field.id));
          if (this.editingFieldId() === field.id) {
            this.cancelEdit();
          }
          this.changed.set(true);
          this.busy.set(false);
        },
        error: (err) => {
          this.busy.set(false);
          this.errorMessage.set(apiErrorMessage(err, 'Unable to delete custom field.'));
        },
      });
    });
  }
}
