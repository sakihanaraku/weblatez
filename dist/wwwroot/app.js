(function () {
  'use strict';

  var renderer = window.WeblatezRenderer.createRenderer();
  var paper = document.getElementById('paper');
  var preview = document.getElementById('preview');
  var webview = window.chrome && window.chrome.webview ? window.chrome.webview : null;

  var currentSource = '';
  var lastStats = { mathCount: 0, errors: [] };
  var savedPreviewScroll = 0;

  function post(message) {
    if (webview) {
      webview.postMessage(message);
    }
  }

  function setEmptyState() {
    paper.innerHTML = '<p class="empty-hint">Type Markdown and LaTeX math on the left; the rendered result appears here in real time.</p>';
    lastStats = { mathCount: 0, errors: [] };
    post({ type: 'rendered', mathCount: 0, errorCount: 0, errors: [] });
  }

  function render(source) {
    currentSource = source == null ? '' : String(source);

    if (!currentSource.trim()) {
      setEmptyState();
      return;
    }

    try {
      var result = renderer.render(currentSource);
      paper.innerHTML = result.html;
      lastStats = result;
      post({
        type: 'rendered',
        mathCount: result.mathCount,
        errorCount: result.errors.length,
        errors: result.errors.map(function (item) {
          return { message: item.message };
        })
      });
    } catch (err) {
      var message = err && err.message ? String(err.message) : String(err);
      paper.innerHTML = '';
      var box = document.createElement('div');
      box.className = 'math-error math-error-block';
      var title = document.createElement('span');
      title.className = 'math-error-title';
      title.textContent = 'Render failed';
      var detail = document.createElement('span');
      detail.className = 'math-error-message';
      detail.textContent = message;
      box.appendChild(title);
      box.appendChild(detail);
      paper.appendChild(box);
      lastStats = { mathCount: 0, errors: [{ tex: '', message: message }] };
      post({ type: 'rendered', mathCount: 0, errorCount: 1, errors: [{ message: message }] });
    }
  }

  // Export is split into synchronous steps so the host can drive it with
  // ExecuteScriptAsync (which returns immediately for JS promises).
  function beginExportLayout() {
    savedPreviewScroll = preview.scrollTop;
    document.documentElement.classList.add('export-mode');
    document.body.classList.add('export-mode');
    window.scrollTo(0, 0);
    return true;
  }

  function isExportReady() {
    var fontsLoaded = !document.fonts || document.fonts.status === 'loaded';
    if (!fontsLoaded) {
      return false;
    }
    var images = paper.querySelectorAll('img');
    for (var i = 0; i < images.length; i++) {
      if (!images[i].complete) {
        return false;
      }
    }
    return true;
  }

  // Returns the exact CSS-pixel region of the white export sheet, plus the
  // scale to use. Chromium's screenshot surface has a maximum texture size, so
  // extremely long documents get a reduced scale instead of a broken image.
  function getExportRect(scale) {
    var requestedScale = Number(scale) > 0 ? Number(scale) : 2;
    var rect = paper.getBoundingClientRect();
    var width = Math.ceil(rect.width);
    var height = Math.ceil(rect.height);
    var maxDimension = 16000;
    var appliedScale = Math.min(requestedScale, maxDimension / width, maxDimension / height);

    return {
      x: Math.max(0, Math.floor(rect.left + window.scrollX)),
      y: Math.max(0, Math.floor(rect.top + window.scrollY)),
      width: width,
      height: height,
      scale: appliedScale,
      requestedScale: requestedScale,
      capped: appliedScale < requestedScale - 0.0001
    };
  }

  function endExport() {
    document.documentElement.classList.remove('export-mode');
    document.body.classList.remove('export-mode');
    window.scrollTo(0, 0);
    preview.scrollTop = savedPreviewScroll;
    return true;
  }

  // Open links in the system browser instead of navigating the preview frame.
  paper.addEventListener('click', function (event) {
    var anchor = event.target && event.target.closest ? event.target.closest('a') : null;
    if (!anchor) {
      return;
    }
    var href = anchor.getAttribute('href') || '';
    if (/^https?:\/\//i.test(href) || /^mailto:/i.test(href)) {
      event.preventDefault();
      if (webview) {
        post({ type: 'openExternal', url: href });
      } else {
        window.open(href, '_blank', 'noopener');
      }
    } else {
      // Relative links and in-page anchors have no target inside the preview.
      event.preventDefault();
    }
  });

  window.Weblatez = {
    setMarkdown: function (source) {
      render(source);
      return true;
    },
    refresh: function () {
      render(currentSource);
      return true;
    },
    getStats: function () {
      return {
        mathCount: lastStats.mathCount,
        errorCount: lastStats.errors.length
      };
    },
    beginExportLayout: beginExportLayout,
    isExportReady: isExportReady,
    getExportRect: getExportRect,
    endExport: endExport
  };

  render('');
  post({ type: 'ready' });
}());
