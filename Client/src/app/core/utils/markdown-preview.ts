function escapeHtml(raw: string): string {
  return raw
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

function formatInline(escaped: string): string {
  return escaped
    .replace(/`([^`]+)`/g, '<code>$1</code>')
    .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>')
    .replace(/\*([^*]+)\*/g, '<em>$1</em>')
    .replace(/\[([^\]]+)\]\((https?:\/\/[^\s)]+)\)/g, (_match, label: string, url: string) => {
      return `<a href="${url}" target="_blank" rel="noopener noreferrer">${label}</a>`;
    });
}

/**
 * Renders lightweight, XSS-safe Markdown preview HTML for card descriptions and comments.
 * All input HTML is escaped before formatting safe Markdown constructs.
 */
export function renderMarkdownPreview(markdown: string | null | undefined): string {
  if (!markdown || !markdown.trim()) {
    return '';
  }

  const lines = markdown.replace(/\r\n/g, '\n').split('\n');
  const html: string[] = [];
  let listMode: 'ul' | 'ol' | null = null;

  const closeList = (): void => {
    if (listMode) {
      html.push(listMode === 'ul' ? '</ul>' : '</ol>');
      listMode = null;
    }
  };

  for (const rawLine of lines) {
    const trimmed = rawLine.trim();
    if (!trimmed) {
      closeList();
      continue;
    }

    const headingMatch = /^(#{1,3})\s+(.+)$/.exec(trimmed);
    if (headingMatch) {
      closeList();
      const level = Math.min(3, headingMatch[1].length) + 1;
      html.push(`<h${level}>${formatInline(escapeHtml(headingMatch[2]))}</h${level}>`);
      continue;
    }

    const taskMatch = /^[-*]\s+\[( |x|X)\]\s+(.+)$/.exec(trimmed);
    if (taskMatch) {
      if (listMode !== 'ul') {
        closeList();
        html.push('<ul class="md-checklist">');
        listMode = 'ul';
      }
      const checked = taskMatch[1].toLowerCase() === 'x';
      const marker = checked ? '&#9745;' : '&#9744;';
      const content = formatInline(escapeHtml(taskMatch[2]));
      html.push(`<li class="md-task-item"><span class="md-check">${marker}</span> ${content}</li>`);
      continue;
    }

    const bulletMatch = /^[-*]\s+(.+)$/.exec(trimmed);
    if (bulletMatch) {
      if (listMode !== 'ul') {
        closeList();
        html.push('<ul>');
        listMode = 'ul';
      }
      html.push(`<li>${formatInline(escapeHtml(bulletMatch[1]))}</li>`);
      continue;
    }

    const orderedMatch = /^\d+\.\s+(.+)$/.exec(trimmed);
    if (orderedMatch) {
      if (listMode !== 'ol') {
        closeList();
        html.push('<ol>');
        listMode = 'ol';
      }
      html.push(`<li>${formatInline(escapeHtml(orderedMatch[1]))}</li>`);
      continue;
    }

    closeList();
    html.push(`<p>${formatInline(escapeHtml(trimmed))}</p>`);
  }

  closeList();
  return html.join('');
}
