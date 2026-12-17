import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { ShortcutsHelpDialogComponent } from './shortcuts-help-dialog.component';

describe('ShortcutsHelpDialogComponent', () => {
  let fixture: ComponentFixture<ShortcutsHelpDialogComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ShortcutsHelpDialogComponent],
      providers: [{ provide: MatDialogRef, useValue: { close: vi.fn() } }],
    }).compileComponents();

    fixture = TestBed.createComponent(ShortcutsHelpDialogComponent);
    fixture.detectChanges();
  });

  it('lists Slide keyboard shortcuts', () => {
    expect(fixture.nativeElement.textContent).toContain('Ctrl + K');
    expect(fixture.nativeElement.textContent).toContain('Global Command Palette');
  });
});
