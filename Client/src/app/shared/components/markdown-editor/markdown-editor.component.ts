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
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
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

interface PendingLinkSelection {
  readonly textareaStart: number;
  readonly textareaEnd: number;
  readonly richRange: Range | null;
}

@Component({
  selector: 'app-markdown-editor',
  imports: [MatButtonModule, MatButtonToggleModule, MatIconModule, MatTooltipModule],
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

  readonly submitShortcut = output<void>();

  private readonly richSurface = viewChild<ElementRef<HTMLDivElement>>('richSurface');
  private readonly markdownTextarea =
    viewChild<ElementRef<HTMLTextAreaElement>>('markdownTextarea');
  private readonly linkUrlInput = viewChild<ElementRef<HTMLInputElement>>('linkUrlInput');

  private readonly cvaDisabled = signal(false);
  protected readonly isDisabled = computed(() => this.disabled() || this.cvaDisabled());
  protected readonly mode = signal<MarkdownEditorMode>(readStoredEditorMode());
  protected readonly previewHtml = computed(() => renderMarkdownPreview(this.value()));
  protected readonly minHeightPx = computed(() => `${Math.max(2, this.minRows()) * 22}px`);

  protected readonly linkBarOpen = signal(false);
  protected readonly linkTextDraft = signal('');
  protected readonly linkUrlDraft = signal('');
  protected readonly linkError = signal<string | null>(null);

  private pendingLinkSelection: PendingLinkSelection | null = null;
  private lastRichRenderedValue: string | null = null;
  private forceRichSync = true;
  private onChange: (value: string) => void = () => undefined;
  private onTouched: () => void = () => undefined;

  constructor() {
    effect(() => {
      const currentMode = this.mode();
      const val = this.value() ?? '';
      const el = this.richSurface()?.nativeElement;
      if (currentMode !== 'rich' || !el) {
        return;
      }
      if (this.forceRichSync || val !== this.lastRichRenderedValue) {
        el.innerHTML = val ? renderMarkdownPreview(val) : '';
        this.lastRichRenderedValue = val;
        this.forceRichSync = false;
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
  }

  protected onRichInput(): void {
    this.syncFromRichDom();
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
    const hasImage =
      (event.clipboardData?.files?.length ?? 0) > 0 ||
      Array.from(event.clipboardData?.items ?? []).some((item) => item.type.startsWith('image/'));
    if (hasImage) {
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
    this.onTouched();
  }

  protected onEditorKeydown(event: KeyboardEvent): void {
    const mod = event.ctrlKey || event.metaKey;
    if (!mod) {
      return;
    }
    const key = event.key.toLowerCase();

    if (key === 'enter') {
      event.preventDefault();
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
      this.applyAction('bold');
    } else if (key === 'i' && !event.shiftKey) {
      event.preventDefault();
      this.applyAction('italic');
    } else if (key === 'x' && event.shiftKey) {
      event.preventDefault();
      this.applyAction('strike');
    } else if (key === 'e' && !event.shiftKey) {
      event.preventDefault();
      this.applyAction('code');
    } else if (key === 'k' && !event.shiftKey) {
      event.preventDefault();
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
