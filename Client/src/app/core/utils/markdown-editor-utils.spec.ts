import { renderMarkdownPreview } from './markdown-preview';
import {
  applyMarkdownToolbarAction,
  htmlToMarkdown,
  isSafeMarkdownUrl,
  normalizeMarkdownUrl,
} from './markdown-editor-utils';

describe('markdown-editor-utils', () => {
  it('validates and normalizes Markdown URLs safely', () => {
    expect(isSafeMarkdownUrl('https://example.com')).toBe(true);
    expect(isSafeMarkdownUrl('http://localhost:4425')).toBe(true);
    expect(isSafeMarkdownUrl('javascript:alert(1)')).toBe(false);
    expect(normalizeMarkdownUrl('docs.example.com/guide')).toBe('https://docs.example.com/guide');
    expect(normalizeMarkdownUrl('javascript:alert(1)')).toBeNull();
    expect(normalizeMarkdownUrl('   ')).toBeNull();
  });

  it('round-trips rich rendered HTML cleanly back to Markdown', () => {
    const source = [
      '# Implementation Plan',
      '',
      'Ship **Slide** *Markdown* ~~legacy~~ with `tokens` and @maya.chen.',
      '',
      '- [x] Parser ready',
      '- [ ] Rich editor',
      '',
      '> Keep links like [Docs](https://example.com/docs) safe',
      '',
      '1. Step one',
      '2. Step two',
      '',
      '---',
      '',
      '```ts',
      'const ready = true;',
      '```',
      '',
      '| Item | State |',
      '| --- | --- |',
      '| Editor | Ready |',
    ].join('\n');

    const root = document.createElement('div');
    root.innerHTML = renderMarkdownPreview(source);
    const roundTripped = htmlToMarkdown(root);

    expect(roundTripped).toContain('# Implementation Plan');
    expect(roundTripped).toContain(
      'Ship **Slide** *Markdown* ~~legacy~~ with `tokens` and @maya.chen.',
    );
    expect(roundTripped).toContain('- [x] Parser ready\n- [ ] Rich editor');
    expect(roundTripped).toContain('> Keep links like [Docs](https://example.com/docs) safe');
    expect(roundTripped).toContain('1. Step one\n2. Step two');
    expect(roundTripped).toContain('---');
    expect(roundTripped).toContain('```ts\nconst ready = true;\n```');
    expect(roundTripped).toContain('| Item | State |\n| --- | --- |\n| Editor | Ready |');
  });

  it('handles browser contenteditable wrapper elements (b, i, s, div, br)', () => {
    const root = document.createElement('div');
    root.innerHTML = '<div><b>Bold </b><i>italic</i></div><div><s>Removed</s><br></div>';
    expect(htmlToMarkdown(root)).toBe('**Bold** *italic*\n\n~~Removed~~');
  });

  it('applies and toggles inline and block Markdown toolbar actions', () => {
    const bold = applyMarkdownToolbarAction('hello world', 6, 11, 'bold');
    expect(bold.value).toBe('hello **world**');

    const unbold = applyMarkdownToolbarAction(
      bold.value,
      bold.selectionStart,
      bold.selectionEnd,
      'bold',
    );
    expect(unbold.value).toBe('hello world');

    const list = applyMarkdownToolbarAction('First\nSecond', 0, 12, 'orderedList');
    expect(list.value).toBe('1. First\n2. Second');

    const unlist = applyMarkdownToolbarAction(list.value, 0, list.value.length, 'orderedList');
    expect(unlist.value).toBe('First\nSecond');

    const link = applyMarkdownToolbarAction('Check docs', 6, 10, 'link', {
      text: 'Slide Docs',
      url: 'example.com/docs',
    });
    expect(link.value).toBe('Check [Slide Docs](https://example.com/docs)');

    const block = applyMarkdownToolbarAction('print(1)', 0, 8, 'codeBlock');
    expect(block.value).toBe('```\nprint(1)\n```');
  });

  it('preserves inline images (via data-md-src) and clickable card refs across rich HTML round-trips', () => {
    const md =
      'See ![diagram](/api/boards/11111111-1111-1111-1111-111111111111/cards/22222222-2222-2222-2222-222222222222/attachments/33333333-3333-3333-3333-333333333333/download) and #SLD-9.';
    const resolved = new Map<string, string>([
      [
        '/api/boards/11111111-1111-1111-1111-111111111111/cards/22222222-2222-2222-2222-222222222222/attachments/33333333-3333-3333-3333-333333333333/download',
        'blob:http://localhost/diagram',
      ],
    ]);
    const root = document.createElement('div');
    root.innerHTML = renderMarkdownPreview(md, { resolvedUrls: resolved });
    expect(htmlToMarkdown(root)).toBe(md);
  });
});
