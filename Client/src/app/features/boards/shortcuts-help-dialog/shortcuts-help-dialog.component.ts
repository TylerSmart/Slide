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
    { keys: 'n', description: 'Quick-add a card in the first board column' },
    { keys: '/', description: 'Focus board card filter input' },
    {
      keys: '1 / 2 / 3 / 4 / 5',
      description: 'Switch between Board, List, Calendar, Analytics, and Backlog / Tree views',
    },
    { keys: 'Shift + Click', description: 'Toggle multi-select on board cards for bulk actions' },
    { keys: '?', description: 'Show keyboard shortcuts help' },
    { keys: 'Esc', description: 'Close card drawer, dialogs, or clear card selection' },
  ];
}
