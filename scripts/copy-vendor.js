// Copies the browser builds of markdown-it and KaTeX into the app's wwwroot.
// Run after `npm install`:  npm run vendor
const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '..');
const vendorDir = path.join(root, 'src', 'Weblatez', 'wwwroot', 'vendor');
const katexDist = path.join(root, 'node_modules', 'katex', 'dist');
const markdownItDist = path.join(root, 'node_modules', 'markdown-it', 'dist');

function copyFile(from, to) {
  fs.mkdirSync(path.dirname(to), { recursive: true });
  fs.copyFileSync(from, to);
}

fs.mkdirSync(vendorDir, { recursive: true });

copyFile(path.join(markdownItDist, 'markdown-it.min.js'), path.join(vendorDir, 'markdown-it.min.js'));
copyFile(path.join(katexDist, 'katex.min.js'), path.join(vendorDir, 'katex.min.js'));
copyFile(path.join(katexDist, 'katex.min.css'), path.join(vendorDir, 'katex.min.css'));

const fontsSrc = path.join(katexDist, 'fonts');
const fontsDst = path.join(vendorDir, 'fonts');
fs.mkdirSync(fontsDst, { recursive: true });
for (const name of fs.readdirSync(fontsSrc)) {
  // Only the web font formats needed by Chromium/WebView2.
  if (/\.(woff2|woff|ttf)$/i.test(name)) {
    copyFile(path.join(fontsSrc, name), path.join(fontsDst, name));
  }
}

copyFile(path.join(root, 'node_modules', 'markdown-it', 'LICENSE'), path.join(vendorDir, 'LICENSE-markdown-it.txt'));
copyFile(path.join(root, 'node_modules', 'katex', 'LICENSE'), path.join(vendorDir, 'LICENSE-katex.txt'));

console.log('Vendor files copied to', vendorDir);
