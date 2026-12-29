import { OverlayContainer } from '@angular/cdk/overlay';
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

  it('stops propagation on Ctrl+K so global Command Palette does not open simultaneously', () => {
    const fixture = TestBed.createComponent(MarkdownEditorComponent);
    fixture.componentRef.setInput('value', 'Hello');
    fixture.componentRef.setInput('inputTestId', 'ctrlk-editor');
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="md-mode-markdown"] button',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const windowHandler = vi.fn();
    window.addEventListener('keydown', windowHandler);

    const textarea = fixture.nativeElement.querySelector(
      'textarea[data-testid="ctrlk-editor"]',
    ) as HTMLTextAreaElement;
    const event = new KeyboardEvent('keydown', {
      key: 'k',
      ctrlKey: true,
      bubbles: true,
      cancelable: true,
    });
    textarea.dispatchEvent(event);
    fixture.detectChanges();

    window.removeEventListener('keydown', windowHandler);
    expect(event.defaultPrevented).toBe(true);
    expect(windowHandler).not.toHaveBeenCalled();
    expect(fixture.nativeElement.querySelector('[data-testid="md-link-bar"]')).toBeTruthy();
  });

  it('triggers @mention and #CARD-KEY autocomplete, inserts selection via Enter, and emits imagePaste on pasted images', () => {
    const overlayContainer = TestBed.inject(OverlayContainer);
    const fixture = TestBed.createComponent(MarkdownEditorComponent);
    fixture.componentRef.setInput('value', 'Ask ');
    fixture.componentRef.setInput('inputTestId', 'ac-editor');
    fixture.componentRef.setInput('mentionCandidates', [
      { username: 'alice', label: 'Owner' },
      { username: 'bob', label: 'Editor' },
    ]);
    fixture.componentRef.setInput('cardRefCandidates', [
      { cardKey: 'SLD-12', title: 'Fix Auth Flow' },
      { cardKey: 'SLD-20', title: 'Ship Search' },
    ]);
    fixture.detectChanges();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="md-mode-markdown"] button',
      ) as HTMLButtonElement
    ).click();
    fixture.detectChanges();

    const textarea = fixture.nativeElement.querySelector(
      'textarea[data-testid="ac-editor"]',
    ) as HTMLTextAreaElement;

    // Trigger @mention autocomplete
    textarea.value = 'Ask @al';
    textarea.setSelectionRange(7, 7);
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    let options = overlayContainer
      .getContainerElement()
      .querySelectorAll('[data-testid="md-autocomplete-option"]');
    expect(options.length).toBe(1);
    expect(options[0].textContent).toContain('@alice');

    textarea.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }),
    );
    fixture.detectChanges();
    expect(fixture.componentInstance.value()).toBe('Ask @alice ');

    // Trigger #CARD-KEY autocomplete
    textarea.value = 'Ask @alice see #SLD-2';
    textarea.setSelectionRange(21, 21);
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    options = overlayContainer
      .getContainerElement()
      .querySelectorAll('[data-testid="md-autocomplete-option"]');
    expect(options.length).toBe(1);
    expect(options[0].textContent).toContain('#SLD-20');

    textarea.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true }),
    );
    fixture.detectChanges();
    expect(fixture.componentInstance.value()).toBe('Ask @alice see #SLD-20 ');

    // Emit imagePaste on clipboard image paste
    const pasted: File[] = [];
    fixture.componentInstance.imagePaste.subscribe((f) => pasted.push(f));
    const pngFile = new File([new Uint8Array([137, 80, 78, 71])], 'shot.png', {
      type: 'image/png',
    });
    const pasteEvent = new Event('paste', { bubbles: true, cancelable: true }) as ClipboardEvent;
    Object.defineProperty(pasteEvent, 'clipboardData', {
      value: { files: [pngFile], items: [] },
    });
    textarea.dispatchEvent(pasteEvent);
    fixture.detectChanges();
    expect(pasted.length).toBe(1);
    expect(pasted[0].name).toBe('shot.png');
  });
});
