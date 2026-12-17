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
    expect(html).toContain('<ol><li>Verify E2E</li></ol>');
  });
});
