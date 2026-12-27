/* help.js — "?" button with the manual of this page in an overlay.
 * The text is one chapter ("## Naam") of /handleiding.md (docs/HANDLEIDING.md); the page says which
 * one with <script src="/js/help.js" data-chapter="Naam">. The game keeps running underneath.
 * Supports only the Markdown the manual uses: ### headings, paragraphs, lists, tables, **bold**.
 */
(function () {
    'use strict';

    const chapter = document.currentScript.dataset.chapter;

    const button = document.createElement('button');
    button.type        = 'button';
    button.id          = 'btnHelp';
    button.className   = 'fab-btn';
    button.title       = 'Handleiding';
    button.setAttribute('aria-label', 'Handleiding');
    button.textContent = '?';

    const dialog = document.createElement('dialog');
    dialog.className = 'help-dialog';
    dialog.innerHTML = `<div class="help-head"><h2></h2><button type="button" class="btn">Sluiten</button></div>
                        <div class="help-body"></div>`;
    dialog.querySelector('h2').textContent = chapter;
    const body = dialog.querySelector('.help-body');
    dialog.querySelector('button').addEventListener('click', () => dialog.close());
    // A tap next to the window closes it too
    dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });

    document.body.append(button, dialog);

    let loaded = false;
    button.addEventListener('click', async () => {
        dialog.showModal();
        if (loaded) return;
        body.textContent = 'Laden…';
        try {
            const resp = await fetch('/handleiding.md');
            if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
            body.innerHTML = render(chapterOf(await resp.text()));
            loaded = true;
        } catch (err) {
            console.error('Failed to load the manual:', err);
            body.textContent = 'De handleiding kon niet geladen worden. Probeer het opnieuw.';
        }
    });

    function chapterOf(markdown) {
        const lines = markdown.split(/\r?\n/);
        const start = lines.indexOf(`## ${chapter}`);
        if (start < 0) throw new Error(`Chapter "${chapter}" not found`);
        const end = lines.findIndex((l, i) => i > start && l.startsWith('## '));
        return lines.slice(start + 1, end < 0 ? lines.length : end);
    }

    function inline(text) {
        return text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
                   .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
    }

    function render(lines) {
        let html = '';
        let open = '';   // the block being built: ul, ol or table
        const close = () => { if (open) html += `</${open}>`; open = ''; };
        const into  = tag => { if (open !== tag) { close(); html += `<${tag}>`; open = tag; } };
        const cells = l => l.split('|').slice(1, -1).map(c => inline(c.trim()));

        lines.forEach((line, i) => {
            const item = /^(-|\d+\.)\s+(.*)$/.exec(line);
            if (line.startsWith('|')) {
                if (/^\|[\s\-:|]+$/.test(line)) return;   // separator under the header row
                const header = open !== 'table';
                into('table');
                const tag = header && (lines[i + 1] || '').startsWith('|') ? 'th' : 'td';
                html += `<tr>${cells(line).map(c => `<${tag}>${c}</${tag}>`).join('')}</tr>`;
            } else if (item) {
                into(item[1] === '-' ? 'ul' : 'ol');
                html += `<li>${inline(item[2])}</li>`;
            } else {
                close();
                if (line.startsWith('### ')) html += `<h3>${inline(line.slice(4))}</h3>`;
                else if (line.trim())        html += `<p>${inline(line)}</p>`;
            }
        });
        close();
        return html;
    }
}());
