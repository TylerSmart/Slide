export interface MarkdownPreviewOptions {
  readonly resolvedUrls?: ReadonlyMap<string, string>;
}

function escapeHtml(raw: string): string {
  return raw
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

function isSafePreviewImageUrl(rawUrl: string): boolean {
  const trimmed = rawUrl.trim();
  if (/^https?:\/\//i.test(trimmed)) {
    return true;
  }
  return /^\/api\/boards\/[0-9a-fA-F-]+\/cards\/[0-9a-fA-F-]+\/attachments\/[0-9a-fA-F-]+\/download$/.test(
    trimmed,
  );
}

function countChar(text: string, ch: string): number {
  let count = 0;
  for (const c of text) {
    if (c === ch) {
      count++;
    }
  }
  return count;
}

function formatEmphasisAndMentions(escaped: string): string {
  return escaped
    .replace(/\*\*([^\n]+?)\*\*/g, '<strong>$1</strong>')
    .replace(/~~([^\n]+?)~~/g, '<del>$1</del>')
    .replace(/\*([^\n*]+?)\*/g, '<em>$1</em>')
    .replace(/(?<![A-Za-z0-9_])_([^\s_][^\n]*?[^\s_]|[^\s_])_(?![A-Za-z0-9_])/g, '<em>$1</em>')
    .replace(/(?<![A-Za-z0-9_])@([A-Za-z0-9_.-]{2,50})/g, '<span class="md-mention">@$1</span>')
    .replace(
      /(?<![A-Za-z0-9_])#([A-Z][A-Z0-9]{1,9}-\d+)\b/g,
      '<a href="#card-$1" class="md-card-ref" data-card-key="$1">#$1</a>',
    );
}

function formatInline(rawText: string, options?: MarkdownPreviewOptions): string {
  const escaped = escapeHtml(rawText);
  const tokens: string[] = [];
  const hold = (html: string): string => {
    const id = tokens.length;
    tokens.push(html);
    return `\uE000${id}\uE001`;
  };

  let intermediate = escaped.replace(/`([^`\n]+)`/g, (_match, code: string) =>
    hold(`<code>${code}</code>`),
  );

  intermediate = intermediate.replace(
    /!\[([^\]\n]*)\]\(([^)\s]+)\)/g,
    (fullMatch, alt: string, rawUrl: string) => {
      if (!isSafePreviewImageUrl(rawUrl)) {
        return fullMatch;
      }
      const resolvedUrl = options?.resolvedUrls?.get(rawUrl) ?? rawUrl;
      return hold(
        `<img class="md-inline-image" src="${resolvedUrl}" data-md-src="${rawUrl}" alt="${alt}" loading="lazy">`,
      );
    },
  );

  intermediate = intermediate.replace(
    /\[([^\]]+)\]\((https?:\/\/[^\s)]+)\)/g,
    (_match, label: string, url: string) =>
      hold(
        `<a href="${url}" target="_blank" rel="noopener noreferrer">${formatEmphasisAndMentions(label)}</a>`,
      ),
  );

  intermediate = intermediate.replace(
    /(^|[\s(])(https?:\/\/[^\s<>\uE000\uE001]+)/g,
    (_match, prefix: string, candidate: string) => {
      let cleanUrl = candidate;
      let suffix = '';
      while (cleanUrl.length > 0) {
        const last = cleanUrl[cleanUrl.length - 1];
        const isTrailingPunct = '.,;:!?'.includes(last);
        const isUnmatchedParen =
          last === ')' && countChar(cleanUrl, ')') > countChar(cleanUrl, '(');
        if (!isTrailingPunct && !isUnmatchedParen) {
          break;
        }
        suffix = last + suffix;
        cleanUrl = cleanUrl.slice(0, -1);
      }
      if (!/^https?:\/\/\S+$/i.test(cleanUrl)) {
        return `${prefix}${candidate}`;
      }
      return `${prefix}${hold(`<a href="${cleanUrl}" target="_blank" rel="noopener noreferrer">${cleanUrl}</a>`)}${suffix}`;
    },
  );

  const formatted = formatEmphasisAndMentions(intermediate);
  return formatted.replace(
    /\uE000(\d+)\uE001/g,
    (_match, indexStr: string) => tokens[Number(indexStr)] ?? '',
  );
}

function splitTableRow(line: string): string[] {
  const stripped = line.trim().replace(/^\|/, '').replace(/\|$/, '');
  return stripped.split('|').map((cell) => cell.trim());
}

function isTableSeparatorLine(line: string): boolean {
  const trimmed = line.trim();
  if (!trimmed.includes('|') && !/^:?-{3,}:?$/.test(trimmed)) {
    return false;
  }
  const cells = splitTableRow(trimmed);
  return cells.length >= 2 && cells.every((cell) => /^:?-{3,}:?$/.test(cell));
}

function sanitizeFenceLang(rawLang: string): string {
  const clean = rawLang.trim().replace(/[^a-zA-Z0-9_+-]/g, '');
  return clean.slice(0, 24);
}

/**
 * Renders lightweight, XSS-safe Markdown preview HTML for card descriptions and comments.
 * All input HTML is escaped before formatting safe Markdown constructs.
 */
export function renderMarkdownPreview(
  markdown: string | null | undefined,
  options?: MarkdownPreviewOptions,
): string {
  if (!markdown || !markdown.trim()) {
    return '';
  }

  const lines = markdown.replace(/\r\n/g, '\n').split('\n');
  const html: string[] = [];
  let index = 0;

  while (index < lines.length) {
    const rawLine = lines[index];
    const trimmed = rawLine.trim();

    if (!trimmed) {
      index++;
      continue;
    }

    // Fenced code blocks ```lang ... ```
    const fenceMatch = /^```([^\s`]*)\s*$/.exec(trimmed);
    if (fenceMatch) {
      const lang = sanitizeFenceLang(fenceMatch[1]);
      const codeLines: string[] = [];
      index++;
      while (index < lines.length && !/^```\s*$/.test(lines[index].trim())) {
        codeLines.push(lines[index]);
        index++;
      }
      if (index < lines.length && /^```\s*$/.test(lines[index].trim())) {
        index++;
      }
      const langAttr = lang ? ` data-lang="${lang}"` : '';
      html.push(
        `<pre class="md-code-block"${langAttr}><code>${escapeHtml(codeLines.join('\n'))}</code></pre>`,
      );
      continue;
    }

    // Horizontal rule --- / *** / ___
    if (/^(-{3,}|\*{3,}|_{3,})$/.test(trimmed)) {
      html.push('<hr>');
      index++;
      continue;
    }

    // Headings # - #### (maps # -> h2 .. #### -> h5 to preserve card heading hierarchy)
    const headingMatch = /^(#{1,4})\s+(.+)$/.exec(trimmed);
    if (headingMatch) {
      const level = Math.min(4, headingMatch[1].length) + 1;
      html.push(`<h${level}>${formatInline(headingMatch[2], options)}</h${level}>`);
      index++;
      continue;
    }

    // GFM tables (header row + separator row + optional body rows)
    if (
      trimmed.includes('|') &&
      index + 1 < lines.length &&
      isTableSeparatorLine(lines[index + 1])
    ) {
      const headerCells = splitTableRow(trimmed);
      index += 2;
      const bodyRows: string[][] = [];
      while (index < lines.length) {
        const bodyTrimmed = lines[index].trim();
        if (!bodyTrimmed || !bodyTrimmed.includes('|')) {
          break;
        }
        bodyRows.push(splitTableRow(bodyTrimmed));
        index++;
      }
      const colCount = headerCells.length;
      const headHtml = headerCells
        .map((cell) => `<th>${formatInline(cell, options)}</th>`)
        .join('');
      const bodyHtml = bodyRows
        .map((row) => {
          const cells = Array.from({ length: colCount }, (_, colIdx) => row[colIdx] ?? '');
          return `<tr>${cells.map((cell) => `<td>${formatInline(cell, options)}</td>`).join('')}</tr>`;
        })
        .join('');
      html.push(
        `<div class="md-table-wrap"><table><thead><tr>${headHtml}</tr></thead>` +
          (bodyHtml ? `<tbody>${bodyHtml}</tbody>` : '') +
          '</table></div>',
      );
      continue;
    }

    // Blockquotes >
    if (/^>\s?(.*)$/.test(trimmed)) {
      const quoteLines: string[] = [];
      while (index < lines.length) {
        const quoteMatch = /^>\s?(.*)$/.exec(lines[index].trim());
        if (!quoteMatch) {
          break;
        }
        quoteLines.push(formatInline(quoteMatch[1], options));
        index++;
      }
      html.push(`<blockquote><p>${quoteLines.join('<br>')}</p></blockquote>`);
      continue;
    }

    // Task checklist items - [x] / - [ ]
    if (/^[-*]\s+\[( |x|X)\]\s*(.*)$/.test(trimmed)) {
      const items: string[] = [];
      while (index < lines.length) {
        const taskMatch = /^[-*]\s+\[( |x|X)\]\s*(.*)$/.exec(lines[index].trim());
        if (!taskMatch) {
          break;
        }
        const checked = taskMatch[1].toLowerCase() === 'x';
        const marker = checked ? '&#9745;' : '&#9744;';
        const content = formatInline(taskMatch[2], options);
        items.push(
          `<li class="md-task-item" data-checked="${checked ? 'true' : 'false'}">` +
            `<span class="md-check" aria-hidden="true">${marker}</span> ` +
            `<span class="md-task-text">${content}</span></li>`,
        );
        index++;
      }
      html.push(`<ul class="md-checklist">${items.join('')}</ul>`);
      continue;
    }

    // Unordered list items - / *
    if (/^[-*]\s+(.+)$/.test(trimmed)) {
      const items: string[] = [];
      while (index < lines.length) {
        const t = lines[index].trim();
        if (/^[-*]\s+\[( |x|X)\]\s*(.*)$/.test(t)) {
          break;
        }
        const bulletMatch = /^[-*]\s+(.+)$/.exec(t);
        if (!bulletMatch) {
          break;
        }
        items.push(`<li>${formatInline(bulletMatch[1], options)}</li>`);
        index++;
      }
      html.push(`<ul>${items.join('')}</ul>`);
      continue;
    }

    // Ordered list items 1. / 2.
    if (/^\d+\.\s+(.+)$/.test(trimmed)) {
      const items: string[] = [];
      while (index < lines.length) {
        const orderedMatch = /^\d+\.\s+(.+)$/.exec(lines[index].trim());
        if (!orderedMatch) {
          break;
        }
        items.push(`<li>${formatInline(orderedMatch[1], options)}</li>`);
        index++;
      }
      html.push(`<ol>${items.join('')}</ol>`);
      continue;
    }

    // Standard paragraph (combines consecutive plain lines with <br>)
    const paraLines: string[] = [];
    while (index < lines.length) {
      const pTrimmed = lines[index].trim();
      if (
        !pTrimmed ||
        /^```/.test(pTrimmed) ||
        /^(-{3,}|\*{3,}|_{3,})$/.test(pTrimmed) ||
        /^(#{1,4})\s+/.test(pTrimmed) ||
        /^>\s?/.test(pTrimmed) ||
        /^[-*]\s+/.test(pTrimmed) ||
        /^\d+\.\s+/.test(pTrimmed) ||
        (pTrimmed.includes('|') &&
          index + 1 < lines.length &&
          isTableSeparatorLine(lines[index + 1]))
      ) {
        break;
      }
      paraLines.push(formatInline(pTrimmed, options));
      index++;
    }
    html.push(`<p>${paraLines.join('<br>')}</p>`);
  }

  return html.join('');
}
