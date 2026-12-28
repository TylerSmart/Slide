import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import {
  MatDialogActions,
  MatDialogContent,
  MatDialogRef,
  MatDialogTitle,
} from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';

interface ShortcutItem {
  readonly keys: string;
  readonly description: string;
}

@Component({
  selector: 'app-shortcuts-help-dialog',
  imports: [MatButtonModule, MatDialogTitle, MatDialogContent, MatDialogActions, MatIconModule],
  templateUrl: './shortcuts-help-dialog.component.html',
  styleUrl: './shortcuts-help-dialog.component.scss',
})
export class ShortcutsHelpDialogComponent {
  protected readonly dialogRef = inject(MatDialogRef<ShortcutsHelpDialogComponent>);

  protected readonly shortcuts: readonly ShortcutItem[] = [
    { keys: 'Ctrl + K / Cmd + K', description: 'Open Global Command Palette & Search' },
    { keys: 'n', description: 'Create a work item in the active column' },
    { keys: '/', description: 'Focus board card filter input' },
    {
      keys: '1 / 2 / 3 / 4 / 5 / 6',
      description:
        'Switch between enabled Board, List, Calendar, Analytics, Backlog, and Timeline views',
    },
    { keys: 'j / k / h / l (or Arrows)', description: 'Move focus across cards and columns' },
    { keys: 'Enter', description: 'Open focused card details drawer' },
    { keys: 'x', description: 'Toggle selection on focused card' },
    { keys: 'm', description: 'Assign / unassign yourself on focused card' },
    { keys: 'i', description: 'Move focused card to In Progress' },
    { keys: 'p', description: 'Cycle priority on focused card' },
    { keys: 'f', description: 'Flag or unflag focused card' },
    { keys: 'c', description: 'Open focused card and jump to comments' },
    { keys: '#', description: 'Archive focused card (with Undo)' },
    { keys: 'Shift + Click', description: 'Toggle multi-select on board cards for bulk actions' },
    { keys: '?', description: 'Show keyboard shortcuts help' },
    { keys: 'Esc', description: 'Close card drawer, dialogs, focus ring, or card selection' },
  ];
}
