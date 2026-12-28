import { renderMarkdownPreview } from './markdown-preview';

describe('renderMarkdownPreview', () => {
  it('returns empty string for null or whitespace input', () => {
    expect(renderMarkdownPreview(null)).toBe('');
    expect(renderMarkdownPreview('   ')).toBe('');
  });

  it('escapes raw HTML tags and unsafe link schemes', () => {
    const html = renderMarkdownPreview(
      '<script>alert(1)</script> [bad](javascript:alert(1)) [ok](https://example.com)',
    );
    expect(html).not.toContain('<script>');
    expect(html).toContain('&lt;script&gt;alert(1)&lt;/script&gt;');
    expect(html).not.toContain('<a href="javascript:');
    expect(html).toContain('[bad](javascript:alert(1))');
    expect(html).toContain('<a href="https://example.com"');
  });

  it('renders headings, emphasis, code, checklists, and lists', () => {
    const md = [
      '# Sprint Notes',
      'Ship **Slide** *v1* with `FractionalIndex`.',
      '- [x] Backend ready',
      '- [ ] Angular UI',
      '1. Verify E2E',
    ].join('\n');

    const html = renderMarkdownPreview(md);
    expect(html).toContain('<h2>Sprint Notes</h2>');
    expect(html).toContain('<strong>Slide</strong>');
    expect(html).toContain('<em>v1</em>');
    expect(html).toContain('<code>FractionalIndex</code>');
    expect(html).toContain('md-checklist');
    expect(html).toContain('data-checked="true"');
    expect(html).toContain('<ol><li>Verify E2E</li></ol>');
  });

  it('renders fenced code blocks, blockquotes, strikethrough, dividers, tables, and mentions', () => {
    const md = [
      '> Inspect **PKCE** flow with @maya.chen',
      '',
      '~~Deprecated~~ endpoint; see [docs](https://example.com/a_b_c/@maya).',
      '',
      '---',
      '',
      '```ts',
      'const x = "<unsafe>";',
      'const ok = a_b_c;',
      '```',
      '',
      '| Role | Scope |',
      '| --- | --- |',
      '| Admin | All |',
    ].join('\n');

    const html = renderMarkdownPreview(md);
    expect(html).toContain(
      '<blockquote><p>Inspect <strong>PKCE</strong> flow with <span class="md-mention">@maya.chen</span></p></blockquote>',
    );
    expect(html).toContain('<del>Deprecated</del>');
    expect(html).toContain('<a href="https://example.com/a_b_c/@maya"');
    expect(html).not.toContain('href="https://example.com/a<em>b</em>c');
    expect(html).toContain('<hr>');
    expect(html).toContain(
      '<pre class="md-code-block" data-lang="ts"><code>const x = &quot;&lt;unsafe&gt;&quot;;\nconst ok = a_b_c;</code></pre>',
    );
    expect(html).toContain(
      '<table><thead><tr><th>Role</th><th>Scope</th></tr></thead><tbody><tr><td>Admin</td><td>All</td></tr></tbody></table>',
    );
  });

  it('keeps underscore identifiers unformatted and isolates inline code spans', () => {
    const html = renderMarkdownPreview('Use `**not_bold**` and var_name_here with _real_italic_.');
    expect(html).toContain('<code>**not_bold**</code>');
    expect(html).toContain('var_name_here');
    expect(html).toContain('<em>real_italic</em>');
  });

  it('renders safe inline images, bare https links, and clickable card refs while blocking unsafe image URLs', () => {
    const resolved = new Map<string, string>([
      [
        '/api/boards/11111111-1111-1111-1111-111111111111/cards/22222222-2222-2222-2222-222222222222/attachments/33333333-3333-3333-3333-333333333333/download',
        'blob:http://localhost/img-1',
      ],
    ]);
    const html = renderMarkdownPreview(
      'See ![shot](/api/boards/11111111-1111-1111-1111-111111111111/cards/22222222-2222-2222-2222-222222222222/attachments/33333333-3333-3333-3333-333333333333/download), ![bad](javascript:alert(1)), https://slide.dev/docs_v2/@team. Check #SLD-42!',
      { resolvedUrls: resolved },
    );

    expect(html).toContain(
      '<img class="md-inline-image" src="blob:http://localhost/img-1" data-md-src="/api/boards/11111111-1111-1111-1111-111111111111/cards/22222222-2222-2222-2222-222222222222/attachments/33333333-3333-3333-3333-333333333333/download" alt="shot" loading="lazy">',
    );
    expect(html).toContain('![bad](javascript:alert(1))');
    expect(html).not.toContain('src="javascript:');
    expect(html).toContain(
      '<a href="https://slide.dev/docs_v2/@team" target="_blank" rel="noopener noreferrer">https://slide.dev/docs_v2/@team</a>.',
    );
    expect(html).toContain(
      '<a href="#card-SLD-42" class="md-card-ref" data-card-key="SLD-42">#SLD-42</a>!',
    );
  });
});
