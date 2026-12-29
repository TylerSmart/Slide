import {
  Component,
  ElementRef,
  computed,
  effect,
  forwardRef,
  input,
  model,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { ConnectedPosition, OverlayModule } from '@angular/cdk/overlay';
import { TextFieldModule } from '@angular/cdk/text-field';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatDividerModule } from '@angular/material/divider';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatListModule } from '@angular/material/list';
import { MatTooltipModule } from '@angular/material/tooltip';
import {
  MarkdownEditorMode,
  MarkdownToolbarAction,
  applyMarkdownToolbarAction,
  htmlToMarkdown,
  normalizeMarkdownUrl,
} from '../../../core/utils/markdown-editor-utils';
import { renderMarkdownPreview } from '../../../core/utils/markdown-preview';

export const MARKDOWN_EDITOR_MODE_STORAGE_KEY = 'slide.markdownEditor.mode';

function readStoredEditorMode(): MarkdownEditorMode {
  if (typeof localStorage === 'undefined') {
    return 'rich';
  }
  try {
    const raw = localStorage.getItem(MARKDOWN_EDITOR_MODE_STORAGE_KEY);
    return raw === 'markdown' ? 'markdown' : 'rich';
  } catch {
    return 'rich';
  }
}

function persistEditorMode(mode: MarkdownEditorMode): void {
  if (mode === 'preview' || typeof localStorage === 'undefined') {
    return;
  }
  try {
    localStorage.setItem(MARKDOWN_EDITOR_MODE_STORAGE_KEY, mode);
  } catch {
    // Ignore storage quota or privacy-mode errors.
  }
}

export interface MarkdownMentionCandidate {
  readonly username: string;
  readonly label?: string;
}

export interface MarkdownCardRefCandidate {
  readonly cardKey: string;
  readonly title: string;
}

interface AutocompleteSuggestion {
  readonly kind: '@' | '#';
  readonly insertText: string;
  readonly cardKey?: string;
  readonly username?: string;
  readonly primary: string;
  readonly secondary: string;
}

interface AutocompleteTriggerContext {
  readonly trigger: '@' | '#';
  readonly query: string;
  readonly startOffset: number;
  readonly endOffset: number;
  readonly textNode: Text | null;
}

interface PendingLinkSelection {
  readonly textareaStart: number;
  readonly textareaEnd: number;
  readonly richRange: Range | null;
}

@Component({
  selector: 'app-markdown-editor',
  imports: [
    OverlayModule,
    TextFieldModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatDividerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatListModule,
    MatTooltipModule,
  ],
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => MarkdownEditorComponent),
      multi: true,
    },
  ],
  templateUrl: './markdown-editor.component.html',
  styleUrl: './markdown-editor.component.scss',
})
export class MarkdownEditorComponent implements ControlValueAccessor {
  readonly value = model<string>('');
  readonly label = input<string>('');
  readonly placeholder = input<string>('Write in Rich Text or Markdown...');
  readonly minRows = input<number>(4);
  readonly maxLength = input<number>(20000);
  readonly compact = input<boolean>(false);
  readonly disabled = input<boolean>(false);
  readonly inputTestId = input<string | null>(null);
  readonly submitHint = input<string | null>(null);
  readonly mentionCandidates = input<readonly MarkdownMentionCandidate[]>([]);
  readonly cardRefCandidates = input<readonly MarkdownCardRefCandidate[]>([]);
  readonly resolvedImageUrls = input<ReadonlyMap<string, string> | undefined>(undefined);

  readonly submitShortcut = output<void>();
  readonly imagePaste = output<File>();

  private readonly richSurface = viewChild<ElementRef<HTMLDivElement>>('richSurface');
  private readonly markdownTextarea =
    viewChild<ElementRef<HTMLTextAreaElement>>('markdownTextarea');
  private readonly linkUrlInput = viewChild<ElementRef<HTMLInputElement>>('linkUrlInput');

  private readonly cvaDisabled = signal(false);
  protected readonly isDisabled = computed(() => this.disabled() || this.cvaDisabled());
  protected readonly mode = signal<MarkdownEditorMode>(readStoredEditorMode());
  protected readonly autocompletePositions: ConnectedPosition[] = [
    {
      originX: 'start',
      originY: 'top',
      overlayX: 'start',
      overlayY: 'bottom',
      offsetY: -4,
    },
    {
      originX: 'start',
      originY: 'bottom',
      overlayX: 'start',
      overlayY: 'top',
      offsetY: 4,
    },
  ];
  protected readonly previewHtml = computed(() =>
    renderMarkdownPreview(this.value(), { resolvedUrls: this.resolvedImageUrls() }),
  );
  protected readonly minHeightPx = computed(() => `${Math.max(2, this.minRows()) * 22}px`);

  protected readonly linkBarOpen = signal(false);
  protected readonly linkTextDraft = signal('');
  protected readonly linkUrlDraft = signal('');
  protected readonly linkError = signal<string | null>(null);

  protected readonly autocompleteContext = signal<AutocompleteTriggerContext | null>(null);
  protected readonly autocompleteActiveIndex = signal(0);
  protected readonly autocompleteSuggestions = computed<readonly AutocompleteSuggestion[]>(() => {
    const ctx = this.autocompleteContext();
    if (!ctx || this.isDisabled() || this.mode() === 'preview') {
      return [];
    }
    const q = ctx.query.trim().toLowerCase();
    if (ctx.trigger === '@') {
      return this.mentionCandidates()
        .filter(
          (c) =>
            !q ||
            c.username.toLowerCase().includes(q) ||
            (c.label?.toLowerCase().includes(q) ?? false),
        )
        .slice(0, 8)
        .map((c) => ({
          kind: '@' as const,
          insertText: `@${c.username}`,
          username: c.username,
          primary: `@${c.username}`,
          secondary: c.label ?? '',
        }));
    }
    return this.cardRefCandidates()
      .filter((c) => !q || c.cardKey.toLowerCase().includes(q) || c.title.toLowerCase().includes(q))
      .slice(0, 8)
      .map((c) => ({
        kind: '#' as const,
        insertText: `#${c.cardKey}`,
        cardKey: c.cardKey,
        primary: `#${c.cardKey}`,
        secondary: c.title,
      }));
  });

  private pendingLinkSelection: PendingLinkSelection | null = null;
  private lastRichRenderedValue: string | null = null;
  private forceRichSync = true;
  private onChange: (value: string) => void = () => undefined;
  private onTouched: () => void = () => undefined;

  constructor() {
    effect(() => {
      const currentMode = this.mode();
      const val = this.value() ?? '';
      const resolvedUrls = this.resolvedImageUrls();
      const el = this.richSurface()?.nativeElement;
      if (currentMode !== 'rich' || !el) {
        return;
      }
      if (this.forceRichSync || val !== this.lastRichRenderedValue) {
        el.innerHTML = val ? renderMarkdownPreview(val, { resolvedUrls }) : '';
        this.lastRichRenderedValue = val;
        this.forceRichSync = false;
      } else if (resolvedUrls && resolvedUrls.size > 0) {
        el.querySelectorAll('img.md-inline-image[data-md-src]').forEach((img) => {
          const mdSrc = img.getAttribute('data-md-src');
          const resolved = mdSrc ? resolvedUrls.get(mdSrc) : undefined;
          if (resolved && img.getAttribute('src') !== resolved) {
            img.setAttribute('src', resolved);
          }
        });
      }
    });
  }

  writeValue(next: string | null): void {
    const normalized = next ?? '';
    this.forceRichSync = true;
    this.value.set(normalized);
  }

  registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.cvaDisabled.set(isDisabled);
  }

  protected setMode(next: MarkdownEditorMode): void {
    if (!next || next === this.mode()) {
      return;
    }
    this.closeLinkBar(false);
    this.dismissAutocomplete();
    if (this.mode() === 'rich') {
      this.syncFromRichDom();
    }
    this.mode.set(next);
    persistEditorMode(next);
    if (next === 'rich') {
      this.forceRichSync = true;
    }
    setTimeout(() => {
      if (next === 'markdown') {
        this.markdownTextarea()?.nativeElement.focus();
      } else if (next === 'rich') {
        this.richSurface()?.nativeElement.focus();
      }
    });
  }

  protected onMarkdownInput(next: string): void {
    const clamped = next.length > this.maxLength() ? next.slice(0, this.maxLength()) : next;
    this.lastRichRenderedValue = null;
    this.value.set(clamped);
    this.onChange(clamped);
    this.updateAutocompleteFromCaret();
  }

  protected onMarkdownPaste(event: ClipboardEvent): void {
    const imageFiles = this.extractClipboardImages(event.clipboardData);
    if (imageFiles.length > 0) {
      event.preventDefault();
      for (const file of imageFiles) {
        this.imagePaste.emit(file);
      }
    }
  }

  protected onRichInput(): void {
    this.syncFromRichDom();
    this.updateAutocompleteFromCaret();
  }

  protected onCaretActivity(): void {
    this.updateAutocompleteFromCaret();
  }

  protected onRichClick(event: MouseEvent): void {
    if (this.isDisabled()) {
      return;
    }
    const target = event.target as HTMLElement | null;
    const checkEl = target?.closest('.md-check') as HTMLElement | null;
    if (!checkEl) {
      return;
    }
    const taskItem = checkEl.closest('li.md-task-item') as HTMLElement | null;
    if (!taskItem) {
      return;
    }
    event.preventDefault();
    const nextChecked = taskItem.getAttribute('data-checked') !== 'true';
    taskItem.setAttribute('data-checked', nextChecked ? 'true' : 'false');
    checkEl.textContent = nextChecked ? '\u2611' : '\u2610';
    this.syncFromRichDom();
  }

  protected onRichPaste(event: ClipboardEvent): void {
    const imageFiles = this.extractClipboardImages(event.clipboardData);
    if (imageFiles.length > 0) {
      event.preventDefault();
      for (const file of imageFiles) {
        this.imagePaste.emit(file);
      }
      return;
    }

    const plainText = event.clipboardData?.getData('text/plain');
    if (plainText === undefined) {
      return;
    }
    event.preventDefault();

    const el = this.richSurface()?.nativeElement;
    if (!el) {
      return;
    }
    const range = this.ensureRichSelection(el);
    range.deleteContents();
    const fragment = document.createDocumentFragment();
    const parts = plainText.replace(/\r\n/g, '\n').split('\n');
    let lastNode: Node | null = null;
    parts.forEach((part, idx) => {
      if (idx > 0) {
        const br = document.createElement('br');
        fragment.appendChild(br);
        lastNode = br;
      }
      if (part) {
        const textNode = document.createTextNode(part);
        fragment.appendChild(textNode);
        lastNode = textNode;
      }
    });
    range.insertNode(fragment);
    if (lastNode) {
      range.setStartAfter(lastNode);
      range.collapse(true);
      const sel = window.getSelection();
      sel?.removeAllRanges();
      sel?.addRange(range);
    }
    this.syncFromRichDom();
  }

  protected onEditorBlur(): void {
    if (this.mode() === 'rich') {
      this.syncFromRichDom();
    }
    this.dismissAutocomplete();
    this.onTouched();
  }

  protected onEditorKeydown(event: KeyboardEvent): void {
    const suggestions = this.autocompleteSuggestions();
    if (!this.linkBarOpen() && this.autocompleteContext() && suggestions.length > 0) {
      if (event.key === 'ArrowDown') {
        event.preventDefault();
        event.stopPropagation();
        this.autocompleteActiveIndex.update((i) => (i + 1) % suggestions.length);
        return;
      }
      if (event.key === 'ArrowUp') {
        event.preventDefault();
        event.stopPropagation();
        this.autocompleteActiveIndex.update(
          (i) => (i - 1 + suggestions.length) % suggestions.length,
        );
        return;
      }
      if (event.key === 'Enter' || event.key === 'Tab') {
        event.preventDefault();
        event.stopPropagation();
        const chosen = suggestions[this.autocompleteActiveIndex()] ?? suggestions[0];
        if (chosen) {
          this.selectAutocompleteSuggestion(chosen);
        }
        return;
      }
      if (event.key === 'Escape') {
        event.preventDefault();
        event.stopPropagation();
        this.dismissAutocomplete();
        return;
      }
    }

    const mod = event.ctrlKey || event.metaKey;
    if (!mod) {
      return;
    }
    const key = event.key.toLowerCase();

    if (key === 'enter') {
      event.preventDefault();
      event.stopPropagation();
      if (this.mode() === 'rich') {
        this.syncFromRichDom();
      }
      this.submitShortcut.emit();
      return;
    }

    if (this.mode() === 'preview' || this.isDisabled()) {
      return;
    }

    if (key === 'b' && !event.shiftKey) {
      event.preventDefault();
      event.stopPropagation();
      this.applyAction('bold');
    } else if (key === 'i' && !event.shiftKey) {
      event.preventDefault();
      event.stopPropagation();
      this.applyAction('italic');
    } else if (key === 'x' && event.shiftKey) {
      event.preventDefault();
      event.stopPropagation();
      this.applyAction('strike');
    } else if (key === 'e' && !event.shiftKey) {
      event.preventDefault();
      event.stopPropagation();
      this.applyAction('code');
    } else if (key === 'k' && !event.shiftKey) {
      event.preventDefault();
      event.stopPropagation();
      this.applyAction('link');
    }
  }

  protected applyAction(action: MarkdownToolbarAction): void {
    if (this.isDisabled() || this.mode() === 'preview') {
      return;
    }

    if (action === 'link') {
      this.openLinkBar();
      return;
    }

    if (this.mode() === 'markdown') {
      this.applyMarkdownAction(action);
      return;
    }

    this.applyRichAction(action);
  }

  protected openLinkBar(): void {
    if (this.isDisabled() || this.mode() === 'preview') {
      return;
    }

    if (this.mode() === 'markdown') {
      const textarea = this.markdownTextarea()?.nativeElement;
      const start = textarea?.selectionStart ?? this.value().length;
      const end = textarea?.selectionEnd ?? start;
      this.pendingLinkSelection = { textareaStart: start, textareaEnd: end, richRange: null };
      this.linkTextDraft.set(this.value().slice(start, end));
    } else {
      const el = this.richSurface()?.nativeElement;
      const sel = window.getSelection();
      let clonedRange: Range | null = null;
      let selectedText = '';
      if (el && sel && sel.rangeCount > 0 && el.contains(sel.anchorNode)) {
        clonedRange = sel.getRangeAt(0).cloneRange();
        selectedText = sel.toString();
      }
      this.pendingLinkSelection = { textareaStart: 0, textareaEnd: 0, richRange: clonedRange };
      this.linkTextDraft.set(selectedText.trim());
    }

    this.linkUrlDraft.set('https://');
    this.linkError.set(null);
    this.linkBarOpen.set(true);
    setTimeout(() => {
      const urlInput = this.linkUrlInput()?.nativeElement;
      if (urlInput) {
        urlInput.focus();
        urlInput.select();
      }
    });
  }

  protected closeLinkBar(restoreFocus = true): void {
    this.linkBarOpen.set(false);
    this.linkError.set(null);
    if (!restoreFocus) {
      this.pendingLinkSelection = null;
      return;
    }
    setTimeout(() => {
      if (this.mode() === 'markdown') {
        this.markdownTextarea()?.nativeElement.focus();
      } else if (this.mode() === 'rich') {
        this.richSurface()?.nativeElement.focus();
      }
      this.pendingLinkSelection = null;
    });
  }

  protected onLinkBarKeydown(event: Event): void {
    if (!(event instanceof KeyboardEvent)) {
      return;
    }
    if (event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      this.closeLinkBar(true);
    } else if (event.key === 'Enter') {
      event.preventDefault();
      event.stopPropagation();
      this.confirmInsertLink();
    }
  }

  protected confirmInsertLink(): void {
    const safeUrl = normalizeMarkdownUrl(this.linkUrlDraft());
    if (!safeUrl) {
      this.linkError.set('Enter a valid http:// or https:// URL.');
      return;
    }
    const label = this.linkTextDraft().trim() || safeUrl;
    const saved = this.pendingLinkSelection;

    if (this.mode() === 'markdown') {
      const start = saved?.textareaStart ?? this.value().length;
      const end = saved?.textareaEnd ?? start;
      const res = applyMarkdownToolbarAction(this.value(), start, end, 'link', {
        text: label,
        url: safeUrl,
      });
      this.commitMarkdownEdit(res.value, res.selectionStart, res.selectionEnd);
    } else {
      const el = this.richSurface()?.nativeElement;
      if (el) {
        const range = this.restoreOrEnsureRichRange(el, saved?.richRange ?? null);
        range.deleteContents();
        const anchor = document.createElement('a');
        anchor.href = safeUrl;
        anchor.target = '_blank';
        anchor.rel = 'noopener noreferrer';
        anchor.textContent = label;
        range.insertNode(anchor);
        range.setStartAfter(anchor);
        range.collapse(true);
        const sel = window.getSelection();
        sel?.removeAllRanges();
        sel?.addRange(range);
        this.syncFromRichDom();
      }
    }

    this.closeLinkBar(true);
  }

  private applyMarkdownAction(action: MarkdownToolbarAction): void {
    const textarea = this.markdownTextarea()?.nativeElement;
    const current = this.value();
    const start = textarea?.selectionStart ?? current.length;
    const end = textarea?.selectionEnd ?? start;
    const res = applyMarkdownToolbarAction(current, start, end, action);
    this.commitMarkdownEdit(res.value, res.selectionStart, res.selectionEnd);
  }

  private commitMarkdownEdit(next: string, selStart: number, selEnd: number): void {
    const clamped = next.length > this.maxLength() ? next.slice(0, this.maxLength()) : next;
    this.lastRichRenderedValue = null;
    this.value.set(clamped);
    this.onChange(clamped);
    setTimeout(() => {
      const textarea = this.markdownTextarea()?.nativeElement;
      if (textarea) {
        textarea.focus();
        textarea.setSelectionRange(
          Math.min(selStart, clamped.length),
          Math.min(selEnd, clamped.length),
        );
      }
    });
  }

  private syncFromRichDom(): void {
    const el = this.richSurface()?.nativeElement;
    if (!el) {
      return;
    }
    let next = htmlToMarkdown(el);
    if (next.length > this.maxLength()) {
      next = next.slice(0, this.maxLength());
    }
    this.lastRichRenderedValue = next;
    if (next !== this.value()) {
      this.value.set(next);
      this.onChange(next);
    }
  }

  private ensureRichSelection(root: HTMLElement): Range {
    const sel = window.getSelection();
    if (sel && sel.rangeCount > 0) {
      const current = sel.getRangeAt(0);
      if (root.contains(current.commonAncestorContainer)) {
        return current;
      }
    }
    root.focus();
    const range = document.createRange();
    range.selectNodeContents(root);
    range.collapse(false);
    sel?.removeAllRanges();
    sel?.addRange(range);
    return range;
  }

  private restoreOrEnsureRichRange(root: HTMLElement, saved: Range | null): Range {
    if (saved && root.contains(saved.commonAncestorContainer)) {
      const sel = window.getSelection();
      sel?.removeAllRanges();
      sel?.addRange(saved);
      return saved;
    }
    return this.ensureRichSelection(root);
  }

  public insertMarkdownAtCursor(snippet: string): void {
    if (this.isDisabled()) {
      return;
    }
    const clean = snippet.trim();
    if (!clean) {
      return;
    }

    if (this.mode() === 'markdown') {
      const textarea = this.markdownTextarea()?.nativeElement;
      const current = this.value();
      const start = textarea?.selectionStart ?? current.length;
      const end = textarea?.selectionEnd ?? start;
      const prefix = start > 0 && !/\s$/.test(current.slice(0, start)) ? ' ' : '';
      const suffix = ' ';
      const next = `${current.slice(0, start)}${prefix}${clean}${suffix}${current.slice(end)}`;
      const cursor = start + prefix.length + clean.length + suffix.length;
      this.commitMarkdownEdit(next, cursor, cursor);
      return;
    }

    if (this.mode() === 'rich') {
      const el = this.richSurface()?.nativeElement;
      if (el) {
        const range = this.ensureRichSelection(el);
        range.deleteContents();
        const imgMatch = /^!\[([^\]]*)\]\(([^)\s]+)\)$/.exec(clean);
        let tailNode: Node;
        if (imgMatch) {
          const img = document.createElement('img');
          img.className = 'md-inline-image';
          const rawUrl = imgMatch[2];
          img.src = this.resolvedImageUrls()?.get(rawUrl) ?? rawUrl;
          img.setAttribute('data-md-src', rawUrl);
          img.alt = imgMatch[1] || 'image';
          img.loading = 'lazy';
          range.insertNode(img);
          const spaceNode = document.createTextNode(' ');
          img.after(spaceNode);
          tailNode = spaceNode;
        } else {
          const textNode = document.createTextNode(`${clean} `);
          range.insertNode(textNode);
          tailNode = textNode;
        }
        const nextRange = document.createRange();
        nextRange.setStartAfter(tailNode);
        nextRange.collapse(true);
        const sel = window.getSelection();
        sel?.removeAllRanges();
        sel?.addRange(nextRange);
        this.syncFromRichDom();
        return;
      }
    }

    const current = this.value();
    const joined = current ? `${current}\n${clean}` : clean;
    this.value.set(joined);
    this.onChange(joined);
  }

  protected dismissAutocomplete(): void {
    this.autocompleteContext.set(null);
    this.autocompleteActiveIndex.set(0);
  }

  protected selectAutocompleteSuggestion(item: AutocompleteSuggestion): void {
    const ctx = this.autocompleteContext();
    if (!ctx) {
      return;
    }

    if (this.mode() === 'markdown') {
      const textarea = this.markdownTextarea()?.nativeElement;
      const current = this.value();
      const inserted = `${item.insertText} `;
      const next = current.slice(0, ctx.startOffset) + inserted + current.slice(ctx.endOffset);
      const nextCursor = ctx.startOffset + inserted.length;
      this.dismissAutocomplete();
      this.commitMarkdownEdit(next, nextCursor, nextCursor);
      if (textarea) {
        textarea.focus();
      }
      return;
    }

    if (this.mode() === 'rich' && ctx.textNode && ctx.textNode.isConnected) {
      const text = ctx.textNode.textContent ?? '';
      const before = text.slice(0, ctx.startOffset);
      const after = text.slice(ctx.endOffset);
      const range = document.createRange();
      range.setStart(ctx.textNode, ctx.startOffset);
      range.setEnd(ctx.textNode, ctx.endOffset);
      range.deleteContents();

      let insertedEl: Node;
      if (item.kind === '@' && item.username) {
        const span = document.createElement('span');
        span.className = 'md-mention';
        span.textContent = `@${item.username}`;
        insertedEl = span;
      } else if (item.kind === '#' && item.cardKey) {
        const link = document.createElement('a');
        link.className = 'md-card-ref';
        link.href = `#card-${item.cardKey}`;
        link.setAttribute('data-card-key', item.cardKey);
        link.textContent = `#${item.cardKey}`;
        insertedEl = link;
      } else {
        insertedEl = document.createTextNode(item.insertText);
      }

      const space = document.createTextNode(after.startsWith(' ') ? '' : ' ');
      range.insertNode(insertedEl);
      if (space.textContent) {
        (insertedEl as ChildNode).after(space);
      } else if (!before && !after) {
        // No extra space node needed
      }

      const cursorRange = document.createRange();
      const anchor = space.textContent ? space : insertedEl;
      cursorRange.setStartAfter(anchor);
      cursorRange.collapse(true);
      const sel = window.getSelection();
      sel?.removeAllRanges();
      sel?.addRange(cursorRange);

      this.dismissAutocomplete();
      this.syncFromRichDom();
    }
  }

  private extractClipboardImages(data: DataTransfer | null): File[] {
    if (!data) {
      return [];
    }
    const files: File[] = [];
    for (const file of Array.from(data.files ?? [])) {
      if (file.type.startsWith('image/')) {
        files.push(file);
      }
    }
    if (files.length > 0) {
      return files;
    }
    for (const item of Array.from(data.items ?? [])) {
      if (item.type.startsWith('image/')) {
        const f = item.getAsFile();
        if (f) {
          files.push(f);
        }
      }
    }
    return files;
  }

  private updateAutocompleteFromCaret(): void {
    if (this.isDisabled() || this.mode() === 'preview' || this.linkBarOpen()) {
      this.dismissAutocomplete();
      return;
    }

    if (this.mode() === 'markdown') {
      const textarea = this.markdownTextarea()?.nativeElement;
      if (!textarea) {
        this.dismissAutocomplete();
        return;
      }
      const cursor = textarea.selectionStart ?? this.value().length;
      const before = this.value().slice(0, cursor);
      const match = /(?:^|[\s(])([@#])([A-Za-z0-9_.-]{0,30})$/.exec(before);
      if (!match) {
        this.dismissAutocomplete();
        return;
      }
      const tokenLen = 1 + match[2].length;
      this.autocompleteContext.set({
        trigger: match[1] as '@' | '#',
        query: match[2],
        startOffset: cursor - tokenLen,
        endOffset: cursor,
        textNode: null,
      });
      this.autocompleteActiveIndex.set(0);
      return;
    }

    const root = this.richSurface()?.nativeElement;
    const sel = typeof window !== 'undefined' ? window.getSelection() : null;
    if (!root || !sel || sel.rangeCount === 0) {
      this.dismissAutocomplete();
      return;
    }
    const range = sel.getRangeAt(0);
    if (
      !range.collapsed ||
      !root.contains(range.startContainer) ||
      range.startContainer.nodeType !== 3
    ) {
      this.dismissAutocomplete();
      return;
    }
    const textNode = range.startContainer as Text;
    const cursor = range.startOffset;
    const before = (textNode.textContent ?? '').slice(0, cursor);
    const match = /(?:^|[\s(\u00a0])([@#])([A-Za-z0-9_.-]{0,30})$/.exec(before);
    if (!match) {
      this.dismissAutocomplete();
      return;
    }
    const tokenLen = 1 + match[2].length;
    this.autocompleteContext.set({
      trigger: match[1] as '@' | '#',
      query: match[2],
      startOffset: cursor - tokenLen,
      endOffset: cursor,
      textNode,
    });
    this.autocompleteActiveIndex.set(0);
  }

  private applyRichAction(action: Exclude<MarkdownToolbarAction, 'link'>): void {
    const el = this.richSurface()?.nativeElement;
    if (!el) {
      return;
    }

    switch (action) {
      case 'bold':
        this.toggleRichInlineTag(el, ['STRONG', 'B'], 'strong', 'bold text');
        break;
      case 'italic':
        this.toggleRichInlineTag(el, ['EM', 'I'], 'em', 'italic text');
        break;
      case 'strike':
        this.toggleRichInlineTag(el, ['DEL', 'S', 'STRIKE'], 'del', 'strikethrough');
        break;
      case 'code':
        this.toggleRichInlineTag(el, ['CODE'], 'code', 'code');
        break;
      case 'heading':
        this.toggleRichBlockTag(el, ['H1', 'H2', 'H3', 'H4', 'H5'], 'h2', 'Heading');
        break;
      case 'quote':
        this.toggleRichBlockTag(el, ['BLOCKQUOTE'], 'blockquote', 'Quote');
        break;
      case 'bulletList':
        this.toggleRichList(el, 'bullet');
        break;
      case 'orderedList':
        this.toggleRichList(el, 'ordered');
        break;
      case 'checklist':
        this.toggleRichList(el, 'checklist');
        break;
      case 'codeBlock': {
        const range = this.ensureRichSelection(el);
        const text = range.toString().trim() || 'code';
        const pre = document.createElement('pre');
        pre.className = 'md-code-block';
        const code = document.createElement('code');
        code.textContent = text;
        pre.appendChild(code);
        range.deleteContents();
        const block = this.findTopLevelBlock(el, range.startContainer);
        if (block && block.parentElement === el) {
          el.insertBefore(pre, block.nextSibling);
        } else {
          el.appendChild(pre);
        }
        const spacer = document.createElement('p');
        spacer.appendChild(document.createElement('br'));
        el.insertBefore(spacer, pre.nextSibling);
        this.selectNodeContents(code);
        break;
      }
      case 'divider': {
        const range = this.ensureRichSelection(el);
        const hr = document.createElement('hr');
        const p = document.createElement('p');
        p.appendChild(document.createElement('br'));
        const block = this.findTopLevelBlock(el, range.startContainer);
        if (block && block.parentElement === el) {
          el.insertBefore(hr, block.nextSibling);
          el.insertBefore(p, hr.nextSibling);
        } else {
          el.appendChild(hr);
          el.appendChild(p);
        }
        const nextRange = document.createRange();
        nextRange.selectNodeContents(p);
        nextRange.collapse(true);
        const sel = window.getSelection();
        sel?.removeAllRanges();
        sel?.addRange(nextRange);
        break;
      }
    }

    this.syncFromRichDom();
  }

  private findAncestorTag(
    node: Node | null,
    root: HTMLElement,
    tags: readonly string[],
  ): HTMLElement | null {
    let cur: Node | null = node;
    while (cur && cur !== root) {
      if (cur.nodeType === 1) {
        const el = cur as HTMLElement;
        if (tags.includes(el.tagName.toUpperCase())) {
          return el;
        }
      }
      cur = cur.parentNode;
    }
    return null;
  }

  private findTopLevelBlock(root: HTMLElement, node: Node | null): HTMLElement | null {
    let cur: Node | null = node;
    while (cur && cur !== root) {
      if (cur.parentNode === root && cur.nodeType === 1) {
        return cur as HTMLElement;
      }
      cur = cur.parentNode;
    }
    return null;
  }

  private selectNodeContents(target: Node): void {
    const range = document.createRange();
    range.selectNodeContents(target);
    const sel = window.getSelection();
    sel?.removeAllRanges();
    sel?.addRange(range);
  }

  private toggleRichInlineTag(
    root: HTMLElement,
    matchTags: readonly string[],
    createTag: string,
    placeholder: string,
  ): void {
    const range = this.ensureRichSelection(root);
    const existing = this.findAncestorTag(range.commonAncestorContainer, root, matchTags);
    if (existing && existing.parentNode) {
      const parent = existing.parentNode;
      const frag = document.createDocumentFragment();
      while (existing.firstChild) {
        frag.appendChild(existing.firstChild);
      }
      parent.replaceChild(frag, existing);
      return;
    }

    const wrapper = document.createElement(createTag);
    if (range.collapsed) {
      wrapper.textContent = placeholder;
      range.insertNode(wrapper);
      this.selectNodeContents(wrapper);
    } else {
      wrapper.appendChild(range.extractContents());
      range.insertNode(wrapper);
      this.selectNodeContents(wrapper);
    }
  }

  private toggleRichBlockTag(
    root: HTMLElement,
    matchTags: readonly string[],
    createTag: 'h2' | 'blockquote',
    fallbackText: string,
  ): void {
    const range = this.ensureRichSelection(root);
    const block = this.findTopLevelBlock(root, range.startContainer);
    if (block && matchTags.includes(block.tagName.toUpperCase())) {
      const p = document.createElement('p');
      if (block.tagName.toUpperCase() === 'BLOCKQUOTE') {
        p.textContent = block.textContent ?? '';
      } else {
        while (block.firstChild) {
          p.appendChild(block.firstChild);
        }
      }
      root.replaceChild(p, block);
      this.selectNodeContents(p);
      return;
    }

    const target = document.createElement(createTag);
    if (block) {
      if (createTag === 'blockquote') {
        const innerP = document.createElement('p');
        while (block.firstChild) {
          innerP.appendChild(block.firstChild);
        }
        if (!innerP.textContent?.trim()) {
          innerP.textContent = fallbackText;
        }
        target.appendChild(innerP);
      } else {
        while (block.firstChild) {
          target.appendChild(block.firstChild);
        }
        if (!target.textContent?.trim()) {
          target.textContent = fallbackText;
        }
      }
      root.replaceChild(target, block);
    } else {
      const content = range.toString().trim() || fallbackText;
      if (createTag === 'blockquote') {
        const innerP = document.createElement('p');
        innerP.textContent = content;
        target.appendChild(innerP);
      } else {
        target.textContent = content;
      }
      range.deleteContents();
      root.appendChild(target);
    }
    this.selectNodeContents(target);
  }

  private toggleRichList(root: HTMLElement, listKind: 'bullet' | 'ordered' | 'checklist'): void {
    const range = this.ensureRichSelection(root);
    const block = this.findTopLevelBlock(root, range.startContainer);
    const existingList = this.findAncestorTag(range.startContainer, root, ['UL', 'OL']);
    const isChecklistEl = existingList?.classList.contains('md-checklist') ?? false;
    const isSameKind =
      (listKind === 'ordered' && existingList?.tagName === 'OL') ||
      (listKind === 'bullet' && existingList?.tagName === 'UL' && !isChecklistEl) ||
      (listKind === 'checklist' && existingList?.tagName === 'UL' && isChecklistEl);

    if (isSameKind && existingList) {
      const frag = document.createDocumentFragment();
      let lastP: HTMLElement | null = null;
      existingList.querySelectorAll(':scope > li').forEach((li) => {
        const p = document.createElement('p');
        const textSpan = li.querySelector('.md-task-text');
        p.textContent = (textSpan ? textSpan.textContent : li.textContent) ?? '';
        frag.appendChild(p);
        lastP = p;
      });
      existingList.parentNode?.replaceChild(frag, existingList);
      if (lastP) {
        this.selectNodeContents(lastP);
      }
      return;
    }

    const listEl = document.createElement(listKind === 'ordered' ? 'ol' : 'ul');
    if (listKind === 'checklist') {
      listEl.className = 'md-checklist';
    }

    const buildItem = (text: string): HTMLLIElement => {
      const li = document.createElement('li');
      if (listKind === 'checklist') {
        li.className = 'md-task-item';
        li.setAttribute('data-checked', 'false');
        const check = document.createElement('span');
        check.className = 'md-check';
        check.setAttribute('aria-hidden', 'true');
        check.textContent = '\u2610';
        const textSpan = document.createElement('span');
        textSpan.className = 'md-task-text';
        textSpan.textContent = text || 'Task item';
        li.appendChild(check);
        li.appendChild(document.createTextNode(' '));
        li.appendChild(textSpan);
        return li;
      }
      li.textContent = text || 'List item';
      return li;
    };

    if (existingList) {
      existingList.querySelectorAll(':scope > li').forEach((oldLi) => {
        const textSpan = oldLi.querySelector('.md-task-text');
        const text = ((textSpan ? textSpan.textContent : oldLi.textContent) ?? '').trim();
        listEl.appendChild(buildItem(text));
      });
      existingList.parentNode?.replaceChild(listEl, existingList);
    } else if (block) {
      const li = buildItem((block.textContent ?? '').trim());
      listEl.appendChild(li);
      root.replaceChild(listEl, block);
    } else {
      const li = buildItem(range.toString().trim());
      listEl.appendChild(li);
      range.deleteContents();
      root.appendChild(listEl);
    }

    const firstLi = listEl.querySelector('li');
    if (firstLi) {
      const targetNode = firstLi.querySelector('.md-task-text') ?? firstLi;
      this.selectNodeContents(targetNode);
    }
  }
}
