import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Component } from '@angular/core';
import {
  MARKDOWN_EDITOR_MODE_STORAGE_KEY,
  MarkdownEditorComponent,
} from './markdown-editor.component';

@Component({
  imports: [ReactiveFormsModule, MarkdownEditorComponent],
  template: `
    <app-markdown-editor
      [formControl]="control"
      label="Notes"
      inputTestId="test-md-input"
    ></app-markdown-editor>
  `,
})
class TestHostComponent {
  readonly control = new FormControl('Initial **text**', { nonNullable: true });
}

describe('MarkdownEditorComponent', () => {
  beforeEach(() => {
    localStorage.removeItem(MARKDOWN_EDITOR_MODE_STORAGE_KEY);
  });

  afterEach(() => {
    localStorage.removeItem(MARKDOWN_EDITOR_MODE_STORAGE_KEY);
  });

  it('defaults to Rich mode, renders formatted Markdown, and switches between Rich, Markdown, and Preview', () => {
    const fixture: ComponentFixture<MarkdownEditorComponent> =
      TestBed.createComponent(MarkdownEditorComponent);
    fixture.componentRef.setInput('value', 'Hello **Slide** with `code`');
    fixture.componentRef.setInput('inputTestId', 'desc-editor');
    fixture.detectChanges();

    const richEl = fixture.nativeElement.querySelector(
      '[data-testid="desc-editor"]',
    ) as HTMLElement;
    expect(richEl.getAttribute('contenteditable')).toBe('true');
    expect(richEl.innerHTML).toContain('<strong>Slide</strong>');
    expect(richEl.innerHTML).toContain('<code>code</code>');

    (
      fixture.nativeElement.querySelector(
        '[data-testid="md-mode-markdown"] button',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    expect(localStorage.getItem(MARKDOWN_EDITOR_MODE_STORAGE_KEY)).toBe('markdown');
    const textarea = fixture.nativeElement.querySelector(
      'textarea[data-testid="desc-editor"]',
    ) as HTMLTextAreaElement;
    expect(textarea.value).toBe('Hello **Slide** with `code`');

    (
      fixture.nativeElement.querySelector(
        '[data-testid="md-mode-preview"] button',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    const preview = fixture.nativeElement.querySelector(
      '[data-testid="md-preview-surface"]',
    ) as HTMLElement;
    expect(preview.innerHTML).toContain('<strong>Slide</strong>');
  });

  it('applies toolbar formatting in Markdown mode and guards Escape in the inline link popover', () => {
    const fixture = TestBed.createComponent(MarkdownEditorComponent);
    fixture.componentRef.setInput('value', 'Ship Slide');
    fixture.componentRef.setInput('inputTestId', 'comment-editor');
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="md-mode-markdown"] button',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const textarea = fixture.nativeElement.querySelector(
      'textarea[data-testid="comment-editor"]',
    ) as HTMLTextAreaElement;
    textarea.setSelectionRange(5, 10);

    (
      fixture.nativeElement.querySelector('[data-testid="md-tool-bold"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(fixture.componentInstance.value()).toBe('Ship **Slide**');

    (
      fixture.nativeElement.querySelector('[data-testid="md-tool-link"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    const linkBar = fixture.nativeElement.querySelector(
      '[data-testid="md-link-bar"]',
    ) as HTMLElement;
    expect(linkBar).toBeTruthy();

    const escUrlInput = linkBar.querySelector(
      '[data-testid="md-link-url-input"]',
    ) as HTMLInputElement;
    const escEvent = new KeyboardEvent('keydown', {
      key: 'Escape',
      bubbles: true,
      cancelable: true,
    });
    escUrlInput.dispatchEvent(escEvent);
    fixture.detectChanges();
    expect(escEvent.defaultPrevented).toBe(true);
    expect(fixture.nativeElement.querySelector('[data-testid="md-link-bar"]')).toBeNull();

    // Insert a link cleanly
    textarea.setSelectionRange(0, 4);
    (
      fixture.nativeElement.querySelector('[data-testid="md-tool-link"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    const urlInput = fixture.nativeElement.querySelector(
      '[data-testid="md-link-url-input"]',
    ) as HTMLInputElement;
    urlInput.value = 'example.com/pkce';
    urlInput.dispatchEvent(new Event('input'));
    (
      fixture.nativeElement.querySelector('[data-testid="md-link-insert-btn"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(fixture.componentInstance.value()).toContain('[Ship](https://example.com/pkce)');
  });

  it('works as a ControlValueAccessor with Reactive Forms and syncs rich input edits back to Markdown', () => {
    const hostFixture = TestBed.createComponent(TestHostComponent);
    hostFixture.detectChanges();

    const richEl = hostFixture.nativeElement.querySelector(
      '[data-testid="test-md-input"]',
    ) as HTMLElement;
    expect(richEl.innerHTML).toContain('<strong>text</strong>');

    richEl.innerHTML = '<p>Updated <strong>rich</strong> item</p><ul><li>One</li></ul>';
    richEl.dispatchEvent(new Event('input'));
    hostFixture.detectChanges();

    expect(hostFixture.componentInstance.control.value).toBe('Updated **rich** item\n\n- One');
  });
});
