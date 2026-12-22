import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { vi } from 'vitest';
import {
  CardFlagDialogComponent,
  CardFlagDialogData,
  CardFlagDialogResult,
} from './card-flag-dialog.component';

describe('CardFlagDialogComponent', () => {
  let closeSpy: ReturnType<typeof vi.fn>;

  async function setup(
    data: CardFlagDialogData,
  ): Promise<ComponentFixture<CardFlagDialogComponent>> {
    closeSpy = vi.fn();
    await TestBed.configureTestingModule({
      imports: [CardFlagDialogComponent],
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close: closeSpy } },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(CardFlagDialogComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('prompts for an optional note when adding a flag and closes with trimmed note or null', async () => {
    const fixture = await setup({
      mode: 'flag',
      cardKey: 'PR-12',
      cardTitle: 'Migrate auth tokens',
    });

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Add Flag');
    expect(el.textContent).toContain('PR-12');
    expect(el.textContent).toContain('Migrate auth tokens');
    expect(el.querySelector('[data-testid="flag-existing-note"]')).toBeNull();

    // Confirm empty optional note -> returns { noteMarkdown: null }
    (el.querySelector('[data-testid="flag-confirm-btn"]') as HTMLButtonElement).click();
    expect(closeSpy).toHaveBeenCalledWith({ noteMarkdown: null } satisfies CardFlagDialogResult);

    closeSpy.mockClear();
    const textarea = el.querySelector('[data-testid="flag-note-input"]') as HTMLTextAreaElement;
    textarea.value = '  Waiting on vendor API key  ';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    (el.querySelector('[data-testid="flag-confirm-btn"]') as HTMLButtonElement).click();
    expect(closeSpy).toHaveBeenCalledWith({
      noteMarkdown: 'Waiting on vendor API key',
    } satisfies CardFlagDialogResult);
  });

  it('shows existing flag note when removing a flag and supports cancel', async () => {
    const fixture = await setup({
      mode: 'unflag',
      cardKey: 'PR-12',
      cardTitle: 'Migrate auth tokens',
      existingFlagNote: 'Waiting on vendor API key',
    });

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Remove Flag');
    expect(el.querySelector('[data-testid="flag-existing-note"]')?.textContent).toContain(
      'Waiting on vendor API key',
    );

    (el.querySelector('[data-testid="flag-cancel-btn"]') as HTMLButtonElement).click();
    expect(closeSpy).toHaveBeenCalledWith();
  });
});
