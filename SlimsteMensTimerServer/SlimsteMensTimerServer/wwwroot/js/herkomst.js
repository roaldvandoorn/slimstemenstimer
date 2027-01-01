/* herkomst.js — attribution list of the pictures of De Galerij, shown on request */

(function () {
    'use strict';

    const button = document.getElementById('btnShow');
    const list   = document.getElementById('creditList');

    const link = (url, text) => {
        if (!/^https?:\/\//.test(url)) return document.createTextNode(text);
        const a = document.createElement('a');
        a.href = url;
        a.textContent = text;
        a.target = '_blank';
        a.rel = 'noopener';
        return a;
    };

    button.addEventListener('click', async () => {
        button.disabled = true;
        try {
            const resp = await fetch('/api/gallery/credits');
            if (!resp.ok) throw new Error(resp.status);
            (await resp.json()).forEach(c => {
                const li = document.createElement('li');
                li.append(`${c.answer} \u2014 ${c.author}, `, link(c.licenseUrl, c.license),
                          ' (', link(c.source, 'bron'), ')');
                list.appendChild(li);
            });
            button.style.display = 'none';
        } catch (err) {
            console.error('credits failed:', err);
            button.disabled = false;
        }
    });
}());
