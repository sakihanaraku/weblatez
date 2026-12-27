'use strict';

const assert = require('assert');
const { renderMarkdown } = require('../src/Weblatez/wwwroot/renderer.js');

let passed = 0;

function test(name, fn) {
  try {
    fn();
    passed++;
    console.log('  ok  ' + name);
  } catch (err) {
    console.error('FAIL  ' + name);
    console.error(err && err.stack ? err.stack : err);
    process.exitCode = 1;
  }
}

function countMatches(text, re) {
  return (text.match(re) || []).length;
}

test('renders inline $...$ and \\(...\\)', () => {
  const r = renderMarkdown('Euler: $e^{i\\pi}+1=0$ and \\(a^2+b^2=c^2\\).');
  assert.strictEqual(r.mathCount, 2);
  assert.strictEqual(r.errors.length, 0);
  assert.strictEqual(countMatches(r.html, /class="katex"/g), 2);
  assert.ok(!r.html.includes('$e^{i\\pi}'));
});

test('renders display $$...$$ with surrounding markdown', () => {
  const r = renderMarkdown('Before\n\n$$\n\\int_0^1 x^2\\,dx = \\frac{1}{3}\n$$\n\nAfter');
  assert.strictEqual(r.mathCount, 1);
  assert.strictEqual(r.errors.length, 0);
  assert.ok(r.html.includes('<p>Before</p>'));
  assert.ok(r.html.includes('class="math-block"'));
  assert.ok(r.html.includes('class="katex-display"'));
  assert.ok(r.html.includes('<p>After</p>'));
});

test('renders single-line display math', () => {
  const r = renderMarkdown('$$E = mc^2$$\n\n\\[a^2 + b^2 = c^2\\]\n\n\\begin{equation}x = 1\\end{equation}');
  assert.strictEqual(r.mathCount, 3);
  assert.strictEqual(r.errors.length, 0);
  assert.strictEqual(countMatches(r.html, /class="math-block"/g), 3);
});

test('renders multi-line \\begin{aligned} block', () => {
  const r = renderMarkdown('\\begin{aligned}\na &= b \\\\\nc &= d\n\\end{aligned}');
  assert.strictEqual(r.mathCount, 1);
  assert.strictEqual(r.errors.length, 0);
  assert.ok(r.html.includes('class="math-block"'));
  assert.ok(r.html.includes('mtable'));
});

test('renders inline $$...$$, \\[...\\] and inline environments', () => {
  const r = renderMarkdown('Text $$a^2$$ text and \\[b^2\\] and x \\begin{pmatrix}1\\\\2\\end{pmatrix} y');
  assert.strictEqual(r.mathCount, 3);
  assert.strictEqual(r.errors.length, 0);
  assert.ok(r.html.includes('math-inline-display'));
});

test('does not parse math inside code spans or fenced code blocks', () => {
  const src = 'Inline `$x^2$` and `\\(y\\)`\n\n```latex\n$$z^2$$\n\\begin{equation}a\\end{equation}\n```';
  const r = renderMarkdown(src);
  assert.strictEqual(r.mathCount, 0);
  assert.strictEqual(r.errors.length, 0);
  assert.ok(r.html.includes('<code>$x^2$</code>'));
  assert.ok(r.html.includes('$$z^2$$'));
});

test('does not treat escaped dollars or currency as math', () => {
  const r1 = renderMarkdown('Price: \\$5 and \\$10.');
  assert.strictEqual(r1.mathCount, 0);
  assert.ok(r1.html.includes('$5'));

  const r2 = renderMarkdown('It costs $5 and $10 today.');
  assert.strictEqual(r2.mathCount, 0);
  assert.ok(r2.html.includes('$5 and $10'));
});

test('allows escaped dollar inside inline math', () => {
  const r = renderMarkdown('$\\$5 + \\$5 = \\$10$');
  assert.strictEqual(r.mathCount, 1);
  assert.strictEqual(r.errors.length, 0);
});

test('leaves unmatched delimiters as literal text', () => {
  const r = renderMarkdown('An unmatched $x and $$y and \\(z');
  assert.strictEqual(r.mathCount, 0);
  assert.strictEqual(r.errors.length, 0);
  assert.ok(r.html.includes('$x'));
  assert.ok(r.html.includes('$$y'));
  assert.ok(r.html.includes('(z'));
  assert.ok(!r.html.includes('class="katex"'));
});

test('reports invalid LaTeX without breaking the rest of the document', () => {
  const r = renderMarkdown('Before\n\n$$\\frac{1}{$$\n\nAfter $x^2$');
  assert.strictEqual(r.mathCount, 2);
  assert.strictEqual(r.errors.length, 1);
  assert.ok(r.errors[0].message.includes('KaTeX parse error'));
  assert.ok(r.html.includes('math-error'));
  assert.ok(r.html.includes('<p>After'));
  assert.ok(r.html.includes('class="katex"'));
});

test('reports unknown commands as LaTeX errors', () => {
  const r = renderMarkdown('$\\notarealcommand{x}$');
  assert.strictEqual(r.mathCount, 1);
  assert.strictEqual(r.errors.length, 1);
  assert.ok(r.html.includes('math-error'));
});

test('renders math inside GFM tables', () => {
  const src = '| A | B |\n| --- | --- |\n| $x^2$ | \\(\\sqrt{2}\\) |';
  const r = renderMarkdown(src);
  assert.strictEqual(r.mathCount, 2);
  assert.strictEqual(r.errors.length, 0);
  assert.ok(r.html.includes('<table>'));
  assert.strictEqual(countMatches(r.html, /class="katex"/g), 2);
});

test('renders block math inside blockquotes and lists', () => {
  const quote = '> $$\n> a^2 + b^2 = c^2\n> $$';
  const r1 = renderMarkdown(quote);
  assert.strictEqual(r1.mathCount, 1);
  assert.strictEqual(r1.errors.length, 0);
  assert.ok(r1.html.includes('<blockquote>'));

  const list = '- item\n- $$\n  x^2 + y^2\n  $$';
  const r2 = renderMarkdown(list);
  assert.strictEqual(r2.mathCount, 1);
  assert.strictEqual(r2.errors.length, 0);
  assert.ok(r2.html.includes('<ul>'));
});

test('terminates a paragraph when a math block follows without a blank line', () => {
  const r = renderMarkdown('A line of text\n$$x^2$$\nAfter');
  assert.strictEqual(r.mathCount, 1);
  assert.strictEqual(r.errors.length, 0);
  assert.ok(r.html.includes('<p>A line of text</p>'));
  assert.ok(r.html.includes('<p>After</p>'));
});

test('handles CRLF line endings', () => {
  const r = renderMarkdown('Title\r\n\r\n$$\r\na+b\r\n$$\r\n\r\nText $c$');
  assert.strictEqual(r.mathCount, 2);
  assert.strictEqual(r.errors.length, 0);
});

test('supports standard Markdown and escapes raw HTML', () => {
  const src = '# Heading\n\n**bold** and [link](https://example.com)\n\n<div>raw</div>\n\n- one\n- two';
  const r = renderMarkdown(src);
  assert.strictEqual(r.mathCount, 0);
  assert.ok(r.html.includes('<h1>Heading</h1>'));
  assert.ok(r.html.includes('<strong>bold</strong>'));
  assert.ok(r.html.includes('<a href="https://example.com">link</a>'));
  assert.ok(r.html.includes('&lt;div&gt;raw&lt;/div&gt;'));
  assert.ok(r.html.includes('<li>one</li>'));
});

test('empty input renders empty HTML without errors', () => {
  const r = renderMarkdown('');
  assert.strictEqual(r.html, '');
  assert.strictEqual(r.mathCount, 0);
  assert.strictEqual(r.errors.length, 0);
});

test('renders the bundled sample document cleanly', () => {
  const fs = require('fs');
  const path = require('path');
  const sample = fs.readFileSync(path.join(__dirname, '..', 'src', 'Weblatez', 'wwwroot', 'sample.md'), 'utf8');
  const r = renderMarkdown(sample);
  assert.strictEqual(r.errors.length, 0);
  assert.ok(r.mathCount >= 12, 'expected at least 12 formulas, got ' + r.mathCount);
});

if (process.exitCode) {
  console.error('\nSome tests failed.');
} else {
  console.log('\nAll ' + passed + ' tests passed.');
}
