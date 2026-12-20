// Minimal offline Markdown renderer for DigitalVikings Studio Command Center.
window.renderMarkdown = function (src) {
  if (!src) return '<p class="muted"><em>(Empty)</em></p>';
  const esc = (s) => s
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;');

  const inline = (s) => {
    let out = esc(s);
    out = out.replace(/`([^`]+)`/g, '<code>$1</code>');
    out = out.replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
    out = out.replace(/\*([^*]+)\*/g, '<em>$1</em>');
    out = out.replace(/\[([^\]]+)\]\(([^)]+)\)/g, '<a href="$2" target="_blank" rel="noopener">$1</a>');
    return out;
  };

  const lines = src.replace(/\r\n/g, '\n').split('\n');
  const html = [];
  let inCode = false;
  let inUl = false;
  let inOl = false;
  let inTable = false;

  const closeLists = () => {
    if (inUl) { html.push('</ul>'); inUl = false; }
    if (inOl) { html.push('</ol>'); inOl = false; }
    if (inTable) { html.push('</tbody></table>'); inTable = false; }
  };

  for (let i = 0; i < lines.length; i++) {
    const raw = lines[i];
    if (raw.trim().startsWith('```')) {
      closeLists();
      if (!inCode) { html.push('<pre><code>'); inCode = true; }
      else { html.push('</code></pre>'); inCode = false; }
      continue;
    }
    if (inCode) { html.push(esc(raw) + '\n'); continue; }

    const t = raw.trim();
    if (!t) { closeLists(); continue; }
    if (/^---+$/.test(t)) { closeLists(); html.push('<hr style="border:none;border-top:1px solid var(--border);margin:14px 0" />'); continue; }

    if (t.startsWith('# ')) { closeLists(); html.push(`<h1>${inline(t.slice(2))}</h1>`); continue; }
    if (t.startsWith('## ')) { closeLists(); html.push(`<h2>${inline(t.slice(3))}</h2>`); continue; }
    if (t.startsWith('### ')) { closeLists(); html.push(`<h3>${inline(t.slice(4))}</h3>`); continue; }
    if (t.startsWith('> ')) { closeLists(); html.push(`<blockquote>${inline(t.slice(2))}</blockquote>`); continue; }

    // Simple pipe tables
    if (t.startsWith('|') && t.endsWith('|')) {
      const cells = t.slice(1, -1).split('|').map(c => c.trim());
      if (!inTable) {
        closeLists();
        const next = (lines[i + 1] || '').trim();
        if (/^\|[\s:|-]+\|$/.test(next)) {
          html.push('<table><thead><tr>' + cells.map(c => `<th>${inline(c)}</th>`).join('') + '</tr></thead><tbody>');
          inTable = true;
          i++;
          continue;
        }
      } else {
        html.push('<tr>' + cells.map(c => `<td>${inline(c)}</td>`).join('') + '</tr>');
        continue;
      }
    }

    const ulMatch = raw.match(/^\s*[-*]\s+(.*)$/);
    if (ulMatch) {
      if (inOl) { html.push('</ol>'); inOl = false; }
      if (!inUl) { html.push('<ul>'); inUl = true; }
      let body = ulMatch[1];
      if (body.startsWith('[x] ') || body.startsWith('[X] ')) body = '☑ ' + inline(body.slice(4));
      else if (body.startsWith('[ ] ')) body = '☐ ' + inline(body.slice(4));
      else body = inline(body);
      html.push(`<li>${body}</li>`);
      continue;
    }

    const olMatch = raw.match(/^\s*\d+\.\s+(.*)$/);
    if (olMatch) {
      if (inUl) { html.push('</ul>'); inUl = false; }
      if (!inOl) { html.push('<ol>'); inOl = true; }
      html.push(`<li>${inline(olMatch[1])}</li>`);
      continue;
    }

    closeLists();
    html.push(`<p>${inline(t)}</p>`);
  }

  closeLists();
  if (inCode) html.push('</code></pre>');
  return html.join('\n');
};
