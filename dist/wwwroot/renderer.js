/*
 * Weblatez renderer: Markdown (markdown-it) + LaTeX math (KaTeX).
 *
 * Works both as a browser global (window.WeblatezRenderer) and as a CommonJS
 * module for unit tests. Math delimiters supported:
 *   inline:  $...$   \(...\)
 *   display: $$...$$ \[...\] \begin{env}...\end{env}
 */
(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory(require('markdown-it'), require('katex'));
  } else {
    root.WeblatezRenderer = factory(root.markdownit, root.katex);
  }
}(typeof globalThis !== 'undefined' ? globalThis : this, function (MarkdownIt, katex) {
  'use strict';

  var BEGIN_ENV_RE = /^\\begin\{([A-Za-z]+\*?)\}/;
  var KATEX_OPTIONS = {
    throwOnError: true,
    strict: 'ignore',
    trust: false,
    output: 'html'
  };

  function isEscaped(src, pos) {
    var count = 0;
    for (var i = pos - 1; i >= 0 && src.charCodeAt(i) === 0x5c; i--) {
      count++;
    }
    return count % 2 === 1;
  }

  // Finds an unescaped occurrence of `needle` in src[from..max-needle.length].
  function findUnescaped(src, needle, from, max) {
    var limit = (max === undefined ? src.length : max) - needle.length;
    for (var i = from; i <= limit; i++) {
      if (src.startsWith(needle, i) && !isEscaped(src, i)) {
        return i;
      }
    }
    return -1;
  }

  function findSingleDollarClose(src, from, max) {
    for (var i = from; i < max; i++) {
      if (src.charAt(i) === '$' && !isEscaped(src, i)) {
        // `$$` is a different delimiter; skip the pair.
        if (src.charAt(i + 1) === '$' && i + 1 < max) {
          i++;
          continue;
        }
        return i;
      }
    }
    return -1;
  }

  // Finds the closing `\)` or `\]`, skipping escaped backslashes such as `\\)`.
  function findBackslashClose(src, from, closeChar, max) {
    for (var i = from; i < max - 1; i++) {
      if (src.charCodeAt(i) === 0x5c) {
        if (src.charAt(i + 1) === closeChar) {
          return i;
        }
        i++; // skip the character after this backslash
      }
    }
    return -1;
  }

  function getBlockLine(state, line) {
    var pos = state.bMarks[line] + state.tShift[line];
    return state.src.slice(pos, state.eMarks[line]);
  }

  function renderTex(tex, displayMode) {
    try {
      var options = {};
      for (var key in KATEX_OPTIONS) {
        if (Object.prototype.hasOwnProperty.call(KATEX_OPTIONS, key)) {
          options[key] = KATEX_OPTIONS[key];
        }
      }
      options.displayMode = displayMode;
      return { html: katex.renderToString(tex, options), error: null };
    } catch (err) {
      var message = err && err.message ? String(err.message) : String(err);
      return { html: null, error: message };
    }
  }

  function errorHtml(tex, message, displayMode, md) {
    var esc = md.utils.escapeHtml;
    return '<span class="math-error' + (displayMode ? ' math-error-block' : '') + '" role="alert">' +
      '<span class="math-error-title">LaTeX render failed</span>' +
      '<code class="math-error-source">' + esc(tex) + '</code>' +
      '<span class="math-error-message">' + esc(message) + '</span>' +
      '</span>';
  }

  function pushMathToken(state, type, content, markup, displayMode) {
    var token = state.push(type, 'math', 0);
    token.content = content;
    token.markup = markup;
    token.meta = { displayMode: displayMode };
    return token;
  }

  // ---------------------------------------------------------------------------
  // Block rule: $$...$$, \[...\], \begin{env}...\end{env} starting a line.
  // ---------------------------------------------------------------------------
  function mathBlock(state, startLine, endLine, silent) {
    if (state.sCount[startLine] - state.blkIndent >= 4) {
      return false;
    }

    var first = getBlockLine(state, startLine);
    var content = null;
    var markup = null;
    var nextLine = startLine;
    var i;

    if (first.startsWith('$$')) {
      markup = '$$';
      var rest = first.slice(2);
      var sameLineClose = findUnescaped(rest, '$$', 0);
      if (sameLineClose >= 0) {
        if (rest.slice(sameLineClose + 2).trim() !== '') {
          return false; // trailing text: let the inline rule handle the paragraph
        }
        content = rest.slice(0, sameLineClose);
      } else {
        var lines = [];
        if (rest.trim() !== '') {
          lines.push(rest);
        }
        var found = false;
        for (i = startLine + 1; i < endLine; i++) {
          var lineText = getBlockLine(state, i);
          var close = findUnescaped(lineText, '$$', 0);
          if (close >= 0) {
            lines.push(lineText.slice(0, close));
            nextLine = i;
            found = true;
            break;
          }
          lines.push(lineText);
        }
        if (!found) {
          return false;
        }
        content = lines.join('\n');
      }
    } else if (first.startsWith('\\[')) {
      markup = '\\[';
      var restBracket = first.slice(2);
      var sameLineBracketClose = findUnescaped(restBracket, '\\]', 0);
      if (sameLineBracketClose >= 0) {
        if (restBracket.slice(sameLineBracketClose + 2).trim() !== '') {
          return false;
        }
        content = restBracket.slice(0, sameLineBracketClose);
      } else {
        var bracketLines = [restBracket];
        var bracketFound = false;
        for (i = startLine + 1; i < endLine; i++) {
          var bracketLine = getBlockLine(state, i);
          var bracketClose = findUnescaped(bracketLine, '\\]', 0);
          if (bracketClose >= 0) {
            bracketLines.push(bracketLine.slice(0, bracketClose));
            nextLine = i;
            bracketFound = true;
            break;
          }
          bracketLines.push(bracketLine);
        }
        if (!bracketFound) {
          return false;
        }
        content = bracketLines.join('\n');
      }
    } else {
      var envMatch = BEGIN_ENV_RE.exec(first);
      if (!envMatch) {
        return false;
      }
      var env = envMatch[1];
      var endTag = '\\end{' + env + '}';
      var endOnFirst = first.indexOf(endTag, envMatch[0].length);
      if (endOnFirst >= 0) {
        if (first.slice(endOnFirst + endTag.length).trim() !== '') {
          return false;
        }
        content = first.slice(0, endOnFirst + endTag.length);
      } else {
        var envLines = [first];
        var envFound = false;
        for (i = startLine + 1; i < endLine; i++) {
          var envLine = getBlockLine(state, i);
          var envEnd = envLine.indexOf(endTag);
          if (envEnd >= 0) {
            envLines.push(envLine.slice(0, envEnd + endTag.length));
            nextLine = i;
            envFound = true;
            break;
          }
          envLines.push(envLine);
        }
        if (!envFound) {
          return false;
        }
        content = envLines.join('\n');
      }
      markup = '\\begin{' + env + '}';
    }

    content = content.trim();
    if (!content) {
      return false;
    }

    if (silent) {
      return true;
    }

    state.line = nextLine + 1;
    var token = pushMathToken(state, 'math_block', content, markup, true);
    token.block = true;
    token.map = [startLine, state.line];
    return true;
  }

  // ---------------------------------------------------------------------------
  // Inline rule: $...$, $$...$$, \(...\), \[...\], \begin{env}...\end{env}.
  // ---------------------------------------------------------------------------
  function mathInline(state, silent) {
    var src = state.src;
    var pos = state.pos;
    var max = state.posMax;
    var ch = src.charAt(pos);
    var delim;
    var content;
    var displayMode;
    var closePos;
    var nextLine;

    if (ch === '$') {
      if (src.charAt(pos + 1) === '$') {
        closePos = findUnescaped(src, '$$', pos + 2, max);
        if (closePos < 0) {
          return false;
        }
        content = src.slice(pos + 2, closePos);
        if (!content.trim()) {
          return false;
        }
        delim = '$$';
        displayMode = true;
        nextLine = closePos + 2;
      } else {
        if (pos + 1 >= max) {
          return false;
        }
        // Opening delimiter must not be followed by whitespace.
        if (/\s/.test(src.charAt(pos + 1))) {
          return false;
        }
        closePos = findSingleDollarClose(src, pos + 1, max);
        if (closePos < 0) {
          return false;
        }
        // Closing delimiter must not be preceded by whitespace or followed by a digit.
        if (/\s/.test(src.charAt(closePos - 1))) {
          return false;
        }
        if (closePos + 1 < max && /[0-9]/.test(src.charAt(closePos + 1))) {
          return false;
        }
        content = src.slice(pos + 1, closePos);
        if (!content) {
          return false;
        }
        delim = '$';
        displayMode = false;
        nextLine = closePos + 1;
      }
    } else if (ch === '\\') {
      var next = src.charAt(pos + 1);
      if (next === '(' || next === '[') {
        closePos = findBackslashClose(src, pos + 2, next === '(' ? ')' : ']', max);
        if (closePos < 0) {
          return false;
        }
        content = src.slice(pos + 2, closePos);
        if (!content.trim()) {
          return false;
        }
        delim = '\\' + next;
        displayMode = next === '[';
        nextLine = closePos + 2;
      } else if (next === 'b' && src.startsWith('\\begin{', pos)) {
        var envMatch = BEGIN_ENV_RE.exec(src.slice(pos, max));
        if (!envMatch) {
          return false;
        }
        var env = envMatch[1];
        var endTag = '\\end{' + env + '}';
        var endIdx = src.indexOf(endTag, pos + envMatch[0].length);
        if (endIdx < 0 || endIdx + endTag.length > max) {
          return false;
        }
        content = src.slice(pos, endIdx + endTag.length);
        delim = '\\begin{' + env + '}';
        displayMode = true;
        nextLine = endIdx + endTag.length;
      } else {
        return false;
      }
    } else {
      return false;
    }

    if (!silent) {
      pushMathToken(state, 'math_inline', content, delim, displayMode);
    }
    state.pos = nextLine;
    return true;
  }

  function mathPlugin(md) {
    md.block.ruler.before('fence', 'math_block', mathBlock, {
      alt: ['paragraph', 'reference', 'blockquote', 'list']
    });
    md.inline.ruler.before('escape', 'math_inline', mathInline);

    md.renderer.rules.math_inline = function (tokens, idx, options, env) {
      env.mathCount = (env.mathCount || 0) + 1;
      var token = tokens[idx];
      var displayMode = !!(token.meta && token.meta.displayMode);
      var result = renderTex(token.content, displayMode);
      if (result.error) {
        env.mathErrors.push({ tex: token.content, message: result.error });
        return '<span class="math-inline math-inline-error">' +
          errorHtml(token.content, result.error, displayMode, md) + '</span>';
      }
      return '<span class="math-inline' + (displayMode ? ' math-inline-display' : '') + '">' +
        result.html + '</span>';
    };

    md.renderer.rules.math_block = function (tokens, idx, options, env) {
      env.mathCount = (env.mathCount || 0) + 1;
      var token = tokens[idx];
      var result = renderTex(token.content, true);
      if (result.error) {
        env.mathErrors.push({ tex: token.content, message: result.error });
        return '<div class="math-block math-block-error">' +
          errorHtml(token.content, result.error, true, md) + '</div>\n';
      }
      return '<div class="math-block">' + result.html + '</div>\n';
    };
  }

  function createRenderer(options) {
    options = options || {};
    var md = new MarkdownIt({
      html: options.html === true,
      linkify: options.linkify !== false,
      typographer: false,
      breaks: false
    });
    md.use(mathPlugin);

    return {
      md: md,
      render: function (source) {
        var env = { mathCount: 0, mathErrors: [] };
        var html = md.render(source == null ? '' : String(source), env);
        return {
          html: html,
          mathCount: env.mathCount,
          errors: env.mathErrors
        };
      }
    };
  }

  return {
    createRenderer: createRenderer,
    renderMarkdown: function (source, options) {
      return createRenderer(options).render(source);
    }
  };
}));
