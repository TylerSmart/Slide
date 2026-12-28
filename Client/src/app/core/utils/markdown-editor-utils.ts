export type MarkdownEditorMode = 'rich' | 'markdown' | 'preview';

export type MarkdownToolbarAction =
  | 'bold'
  | 'italic'
  | 'strike'
  | 'code'
  | 'heading'
  | 'quote'
  | 'bulletList'
  | 'orderedList'
  | 'checklist'
  | 'codeBlock'
  | 'link'
  | 'divider';

export interface MarkdownLinkPayload {
  readonly text: string;
  readonly url: string;
}

export interface MarkdownEditResult {
  readonly value: string;
  readonly selectionStart: number;
  readonly selectionEnd: number;
}

export function isSafeMarkdownUrl(raw: string | null | undefined): boolean {
  if (!raw) {
    return false;
  }
  const trimmed = raw.trim();
  if (!/^https?:\/\//i.test(trimmed)) {
    return false;
  }
  try {
    const parsed = new URL(trimmed);
    return parsed.protocol === 'http:' || parsed.protocol === 'https:';
  } catch {
    return false;
  }
}

export function normalizeMarkdownUrl(raw: string | null | undefined): string | null {
  if (!raw) {
    return null;
  }
  const trimmed = raw.trim();
  if (!trimmed) {
    return null;
  }
  if (/^https?:\/\//i.test(trimmed)) {
    return isSafeMarkdownUrl(trimmed) ? trimmed : null;
  }
  if (/^[a-z][a-z0-9+.-]*:/i.test(trimmed)) {
    return null;
  }
  const candidate = `https://${trimmed}`;
  return isSafeMarkdownUrl(candidate) ? candidate : null;
}

function wrapInlineToken(rawText: string, prefix: string, suffix = prefix): string {
  if (!rawText) {
    return '';
  }
  const leading = /^\s+/.exec(rawText)?.[0] ?? '';
  const trailing = /\s+$/.exec(rawText)?.[0] ?? '';
  const core = rawText.trim();
  if (!core) {
    return rawText;
  }
  return `${leading}${prefix}${core}${suffix}${trailing}`;
}

function serializeInlineChildren(node: Node): string {
  let out = '';
  node.childNodes.forEach((child) => {
    out += serializeInlineNode(child);
  });
  return out;
}

function serializeInlineNode(node: Node): string {
  if (node.nodeType === 3) {
    return (node.textContent ?? '').replace(/\u00a0/g, ' ');
  }
  if (node.nodeType !== 1) {
    return '';
  }

  const el = node as HTMLElement;
  const tag = el.tagName.toUpperCase();

  if (el.classList.contains('md-check')) {
    return '';
  }

  switch (tag) {
    case 'BR':
      return '\n';
    case 'STRONG':
    case 'B':
      return wrapInlineToken(serializeInlineChildren(el), '**');
    case 'EM':
    case 'I':
      return wrapInlineToken(serializeInlineChildren(el), '*');
    case 'DEL':
    case 'S':
    case 'STRIKE':
      return wrapInlineToken(serializeInlineChildren(el), '~~');
    case 'CODE': {
      if (el.parentElement?.tagName.toUpperCase() === 'PRE') {
        return el.textContent ?? '';
      }
      const code = (el.textContent ?? '').replace(/\r?\n/g, ' ');
      return code ? `\`${code}\`` : '';
    }
    case 'A': {
      if (el.classList.contains('md-card-ref')) {
        const key =
          el.getAttribute('data-card-key')?.trim() ||
          (el.textContent ?? '').replace(/^#/, '').trim();
        return key ? `#${key}` : '';
      }
      const label = serializeInlineChildren(el).trim() || el.textContent?.trim() || '';
      const href = el.getAttribute('href')?.trim() ?? '';
      if (label && isSafeMarkdownUrl(href)) {
        return label === href ? href : `[${label}](${href})`;
      }
      return label;
    }
    case 'IMG': {
      const mdSrc = el.getAttribute('data-md-src')?.trim() || el.getAttribute('src')?.trim() || '';
      const alt = (el.getAttribute('alt') ?? 'image').replace(/[[\]\r\n]/g, '');
      if (
        mdSrc &&
        (isSafeMarkdownUrl(mdSrc) ||
          /^\/api\/boards\/[0-9a-fA-F-]+\/cards\/[0-9a-fA-F-]+\/attachments\/[0-9a-fA-F-]+\/download$/.test(
            mdSrc,
          ))
      ) {
        return `![${alt}](${mdSrc})`;
      }
      return '';
    }
    case 'BUTTON': {
      if (el.classList.contains('md-card-ref')) {
        const key =
          el.getAttribute('data-card-key')?.trim() ||
          (el.textContent ?? '').replace(/^#/, '').trim();
        return key ? `#${key}` : '';
      }
      return serializeInlineChildren(el);
    }
    case 'SPAN':
      if (el.classList.contains('md-mention')) {
        return (el.textContent ?? '').trim();
      }
      return serializeInlineChildren(el);
    default:
      return serializeInlineChildren(el);
  }
}

function serializeTable(tableEl: HTMLElement): string {
  const rows: string[][] = [];
  tableEl.querySelectorAll('tr').forEach((tr) => {
    const cells: string[] = [];
    tr.querySelectorAll('th, td').forEach((cell) => {
      cells.push(serializeInlineChildren(cell).replace(/\s+/g, ' ').trim());
    });
    if (cells.length > 0) {
      rows.push(cells);
    }
  });
  if (rows.length === 0) {
    return '';
  }
  const colCount = Math.max(...rows.map((r) => r.length));
  const formatRow = (row: string[]): string =>
    `| ${Array.from({ length: colCount }, (_, i) => row[i] ?? '').join(' | ')} |`;
  const separator = `| ${Array.from({ length: colCount }, () => '---').join(' | ')} |`;
  const body = rows.slice(1).map(formatRow);
  return [formatRow(rows[0]), separator, ...body].join('\n');
}

function isTaskItemChecked(li: Element): boolean {
  const attr = li.getAttribute('data-checked');
  if (attr === 'true') {
    return true;
  }
  if (attr === 'false') {
    return false;
  }
  const checkbox = li.querySelector('input[type="checkbox"]') as HTMLInputElement | null;
  if (checkbox) {
    return checkbox.checked;
  }
  const markerText = li.querySelector('.md-check')?.textContent?.trim() ?? '';
  return markerText === '\u2611' || markerText === '☑';
}

function serializeBlockNode(node: Node): string[] {
  if (node.nodeType === 3) {
    const text = (node.textContent ?? '').replace(/\u00a0/g, ' ').trim();
    return text ? [text] : [];
  }
  if (node.nodeType !== 1) {
    return [];
  }

  const el = node as HTMLElement;
  const tag = el.tagName.toUpperCase();

  switch (tag) {
    case 'HR':
      return ['---'];
    case 'PRE': {
      const lang = el.getAttribute('data-lang')?.trim() ?? '';
      const codeNode = el.querySelector('code');
      const raw = (codeNode ? codeNode.textContent : el.textContent) ?? '';
      const cleaned = raw.replace(/\r\n/g, '\n').replace(/\n+$/, '');
      return [`\`\`\`${lang}\n${cleaned}\n\`\`\``];
    }
    case 'H1':
    case 'H2': {
      const text = serializeInlineChildren(el).trim();
      return text ? [`# ${text}`] : [];
    }
    case 'H3': {
      const text = serializeInlineChildren(el).trim();
      return text ? [`## ${text}`] : [];
    }
    case 'H4': {
      const text = serializeInlineChildren(el).trim();
      return text ? [`### ${text}`] : [];
    }
    case 'H5':
    case 'H6': {
      const text = serializeInlineChildren(el).trim();
      return text ? [`#### ${text}`] : [];
    }
    case 'BLOCKQUOTE': {
      const inner = serializeBlockChildren(el);
      const quoteLines = inner
        .flatMap((block) => block.split('\n'))
        .map((line) => (line ? `> ${line}` : '>'));
      return quoteLines.length > 0 ? [quoteLines.join('\n')] : [];
    }
    case 'UL': {
      const isChecklist =
        el.classList.contains('md-checklist') ||
        Boolean(el.querySelector(':scope > li.md-task-item'));
      const lines: string[] = [];
      el.querySelectorAll(':scope > li').forEach((li) => {
        const text = serializeInlineChildren(li).trim();
        if (isChecklist || li.classList.contains('md-task-item')) {
          const checked = isTaskItemChecked(li);
          lines.push(`- [${checked ? 'x' : ' '}] ${text}`.trimEnd());
        } else {
          lines.push(`- ${text}`.trimEnd());
        }
      });
      return lines.length > 0 ? [lines.join('\n')] : [];
    }
    case 'OL': {
      const lines: string[] = [];
      el.querySelectorAll(':scope > li').forEach((li, idx) => {
        const text = serializeInlineChildren(li).trim();
        lines.push(`${idx + 1}. ${text}`.trimEnd());
      });
      return lines.length > 0 ? [lines.join('\n')] : [];
    }
    case 'TABLE': {
      const tableMd = serializeTable(el);
      return tableMd ? [tableMd] : [];
    }
    case 'DIV': {
      if (el.classList.contains('md-table-wrap')) {
        const tableEl = el.querySelector('table');
        if (tableEl) {
          const tableMd = serializeTable(tableEl);
          return tableMd ? [tableMd] : [];
        }
      }
      const hasBlockChildren = Array.from(el.children).some((child) =>
        [
          'P',
          'DIV',
          'H1',
          'H2',
          'H3',
          'H4',
          'H5',
          'H6',
          'UL',
          'OL',
          'PRE',
          'BLOCKQUOTE',
          'HR',
          'TABLE',
        ].includes(child.tagName.toUpperCase()),
      );
      if (hasBlockChildren) {
        return serializeBlockChildren(el);
      }
      const text = serializeInlineChildren(el).replace(/\n+$/, '').trim();
      return text ? [text] : [];
    }
    case 'P': {
      const text = serializeInlineChildren(el).replace(/\n+$/, '').trim();
      return text ? [text] : [];
    }
    default: {
      const text = serializeInlineNode(el).trim();
      return text ? [text] : [];
    }
  }
}

function serializeBlockChildren(container: HTMLElement): string[] {
  const blocks: string[] = [];
  let inlineBuffer = '';

  const flushInline = (): void => {
    const trimmed = inlineBuffer.replace(/\n+$/, '').trim();
    if (trimmed) {
      blocks.push(trimmed);
    }
    inlineBuffer = '';
  };

  container.childNodes.forEach((child) => {
    if (child.nodeType === 3) {
      inlineBuffer += (child.textContent ?? '').replace(/\u00a0/g, ' ');
      return;
    }
    if (child.nodeType !== 1) {
      return;
    }
    const el = child as HTMLElement;
    const tag = el.tagName.toUpperCase();
    const isBlock = [
      'P',
      'DIV',
      'H1',
      'H2',
      'H3',
      'H4',
      'H5',
      'H6',
      'UL',
      'OL',
      'PRE',
      'BLOCKQUOTE',
      'HR',
      'TABLE',
    ].includes(tag);

    if (!isBlock) {
      inlineBuffer += serializeInlineNode(el);
    } else {
      flushInline();
      blocks.push(...serializeBlockNode(el));
    }
  });

  flushInline();
  return blocks;
}

/**
 * Converts Rich Text `contenteditable` HTML rendered by `renderMarkdownPreview` back to Markdown.
 */
export function htmlToMarkdown(root: HTMLElement | null | undefined): string {
  if (!root) {
    return '';
  }
  return serializeBlockChildren(root).join('\n\n').trim();
}

function toggleInlineWrap(
  value: string,
  start: number,
  end: number,
  marker: string,
  placeholder: string,
): MarkdownEditResult {
  const selected = value.slice(start, end);
  const mLen = marker.length;

  // Case 1: Selection itself includes markers (e.g. "**bold**")
  if (selected.length >= mLen * 2 && selected.startsWith(marker) && selected.endsWith(marker)) {
    const unwrapped = selected.slice(mLen, selected.length - mLen);
    return {
      value: value.slice(0, start) + unwrapped + value.slice(end),
      selectionStart: start,
      selectionEnd: start + unwrapped.length,
    };
  }

  // Case 2: Selection is tightly surrounded by markers (e.g. **[selected]**)
  if (
    start >= mLen &&
    value.slice(start - mLen, start) === marker &&
    value.slice(end, end + mLen) === marker
  ) {
    return {
      value: value.slice(0, start - mLen) + selected + value.slice(end + mLen),
      selectionStart: start - mLen,
      selectionEnd: end - mLen,
    };
  }

  const content = selected || placeholder;
  const wrapped = `${marker}${content}${marker}`;
  return {
    value: value.slice(0, start) + wrapped + value.slice(end),
    selectionStart: start + mLen,
    selectionEnd: start + mLen + content.length,
  };
}

function toggleLinePrefix(
  value: string,
  start: number,
  end: number,
  mode: 'heading' | 'quote' | 'bulletList' | 'orderedList' | 'checklist',
): MarkdownEditResult {
  const lineStart = value.lastIndexOf('\n', Math.max(0, start - 1)) + 1;
  const rawLineEnd = value.indexOf('\n', end);
  const lineEnd = rawLineEnd === -1 ? value.length : rawLineEnd;
  const block = value.slice(lineStart, lineEnd);
  const lines = block.split('\n');

  let updatedLines: string[];
  switch (mode) {
    case 'heading': {
      const allHeading = lines.every((l) => !l.trim() || /^#{1,4}\s+/.test(l));
      updatedLines = lines.map((l) => {
        if (!l.trim() && lines.length > 1) {
          return l;
        }
        return allHeading ? l.replace(/^#{1,4}\s+/, '') : `# ${l.replace(/^#{1,4}\s+/, '')}`;
      });
      break;
    }
    case 'quote': {
      const allQuote = lines.every((l) => !l.trim() || /^>\s?/.test(l));
      updatedLines = lines.map((l) => {
        if (!l.trim() && lines.length > 1) {
          return l;
        }
        return allQuote ? l.replace(/^>\s?/, '') : `> ${l}`;
      });
      break;
    }
    case 'bulletList': {
      const allBullet = lines.every((l) => !l.trim() || /^[-*]\s+/.test(l));
      updatedLines = lines.map((l) => {
        if (!l.trim() && lines.length > 1) {
          return l;
        }
        return allBullet ? l.replace(/^[-*]\s+/, '') : `- ${l}`;
      });
      break;
    }
    case 'orderedList': {
      const allOrdered = lines.every((l) => !l.trim() || /^\d+\.\s+/.test(l));
      let counter = 1;
      updatedLines = lines.map((l) => {
        if (!l.trim() && lines.length > 1) {
          return l;
        }
        return allOrdered ? l.replace(/^\d+\.\s+/, '') : `${counter++}. ${l}`;
      });
      break;
    }
    case 'checklist': {
      const allChecklist = lines.every((l) => !l.trim() || /^[-*]\s+\[( |x|X)\]\s*/.test(l));
      updatedLines = lines.map((l) => {
        if (!l.trim() && lines.length > 1) {
          return l;
        }
        return allChecklist ? l.replace(/^[-*]\s+\[( |x|X)\]\s*/, '') : `- [ ] ${l}`;
      });
      break;
    }
  }

  const nextBlock = updatedLines.join('\n');
  const nextValue = value.slice(0, lineStart) + nextBlock + value.slice(lineEnd);
  return {
    value: nextValue,
    selectionStart: lineStart,
    selectionEnd: lineStart + nextBlock.length,
  };
}

/**
 * Applies a Markdown toolbar formatting action to a plain-text Markdown string around `[selectionStart, selectionEnd]`.
 */
export function applyMarkdownToolbarAction(
  value: string,
  selectionStart: number,
  selectionEnd: number,
  action: MarkdownToolbarAction,
  linkPayload?: MarkdownLinkPayload,
): MarkdownEditResult {
  const start = Math.max(0, Math.min(selectionStart, value.length));
  const end = Math.max(start, Math.min(selectionEnd, value.length));
  const selected = value.slice(start, end);

  switch (action) {
    case 'bold':
      return toggleInlineWrap(value, start, end, '**', 'bold text');
    case 'italic':
      return toggleInlineWrap(value, start, end, '*', 'italic text');
    case 'strike':
      return toggleInlineWrap(value, start, end, '~~', 'strikethrough');
    case 'code':
      return toggleInlineWrap(value, start, end, '`', 'code');
    case 'heading':
    case 'quote':
    case 'bulletList':
    case 'orderedList':
    case 'checklist':
      return toggleLinePrefix(value, start, end, action);
    case 'codeBlock': {
      const body = selected || 'code';
      const needsLeadingNewline = start > 0 && value[start - 1] !== '\n' ? '\n' : '';
      const needsTrailingNewline = end < value.length && value[end] !== '\n' ? '\n' : '';
      const fenceStart = `${needsLeadingNewline}\`\`\`\n`;
      const inserted = `${fenceStart}${body}\n\`\`\`${needsTrailingNewline}`;
      const cursorStart = start + fenceStart.length;
      return {
        value: value.slice(0, start) + inserted + value.slice(end),
        selectionStart: cursorStart,
        selectionEnd: cursorStart + body.length,
      };
    }
    case 'link': {
      const safeUrl = normalizeMarkdownUrl(linkPayload?.url) ?? 'https://';
      const label = (linkPayload?.text || selected || 'link text').trim() || 'link text';
      const inserted = `[${label}](${safeUrl})`;
      return {
        value: value.slice(0, start) + inserted + value.slice(end),
        selectionStart: start + inserted.length,
        selectionEnd: start + inserted.length,
      };
    }
    case 'divider': {
      const before =
        start > 0 && !value.slice(0, start).endsWith('\n\n')
          ? value.slice(0, start).endsWith('\n')
            ? '\n'
            : '\n\n'
          : '';
      const after =
        end < value.length && !value.slice(end).startsWith('\n\n')
          ? value.slice(end).startsWith('\n')
            ? '\n'
            : '\n\n'
          : '';
      const inserted = `${before}---${after || '\n'}`;
      const nextCursor = start + inserted.length;
      return {
        value: value.slice(0, start) + inserted + value.slice(end),
        selectionStart: nextCursor,
        selectionEnd: nextCursor,
      };
    }
  }
}
