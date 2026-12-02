(() => {
  const ROUNDS = [
    ['round369', '3-6-9'], ['opendeur', 'Open Deur'], ['puzzel', 'Puzzel'],
    ['ingelijst', 'Ingelijst'], ['finale', 'Finale'],
  ];
  const $ = id => document.getElementById(id);
  let round = 'round369';
  let data = null;

  function el(tag, text, cls) {
    const e = document.createElement(tag);
    if (text !== undefined) e.textContent = text;
    if (cls) e.className = cls;
    return e;
  }

  function denied() { $('denied').style.display = 'block'; $('main').style.display = 'none'; }

  async function load() {
    const resp = await fetch(`/api/questions/bank/${round}`);
    if (resp.status === 403) return denied();
    data = await resp.json();
    render();
  }

  function render() {
    const f = $('filter').value.trim().toLowerCase();
    $('summary').textContent =
      `${data.total} actieve vragen, ${data.unused} nog niet gebruikt` +
      (data.questions.length !== data.total ? ` (${data.questions.length - data.total} uitgeschakeld)` : '');
    $('exportLink').href = `/api/questions/bank/${round}/export`;
    const body = $('rows');
    body.replaceChildren();
    for (const q of data.questions) {
      const answers = round === 'puzzel'
        ? q.answers.map((a, i) => `${a}: ${q.concepts.slice(i * 4, i * 4 + 4).join(', ')}`).join(' | ')
        : q.answers.join(' · ');
      if (f && !(q.text + ' ' + answers).toLowerCase().includes(f)) continue;
      const tr = el('tr');
      if (q.disabled) tr.className = 'off';
      const td0 = el('td');
      const cb = document.createElement('input');
      cb.type = 'checkbox';
      cb.checked = !q.disabled;
      cb.title = 'Vraag aan/uit';
      cb.addEventListener('change', async () => {
        const r = await fetch(`/api/questions/bank/${round}/${q.key}/disabled`, {
          method: 'PUT', headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ disabled: !cb.checked }),
        });
        if (r.ok) load(); else cb.checked = !cb.checked;
      });
      td0.append(cb);
      tr.append(td0, el('td', q.text), el('td', answers),
                el('td', q.origin === 'seed' ? 'ingebouwd' : q.origin),
                el('td', q.used ? 'ja' : ''));
      body.append(tr);
    }
  }

  // ── import ─────────────────────────────────────────────────────────────
  async function importCsv(commit) {
    const text = $('csv').value;
    if (!text.trim()) { $('importMsg').textContent = 'Geen CSV opgegeven.'; return; }
    const resp = await fetch(`/api/questions/bank/${round}/import?commit=${commit}`, {
      method: 'POST', headers: { 'Content-Type': 'text/plain; charset=utf-8' }, body: text,
    });
    if (resp.status === 403) return denied();
    const rep = await resp.json();
    const rows = $('reportRows');
    rows.replaceChildren();
    for (const e of rep.fileErrors) {
      const tr = el('tr'); tr.append(el('td', '—'), el('td', 'Bestand'), el('td', e, 'err')); rows.append(tr);
    }
    for (const r of rep.rows) {
      const tr = el('tr');
      const res = el('td');
      if (r.ok && !r.warnings.length) res.append(el('span', 'OK', 'ok'));
      for (const e of r.errors) res.append(el('div', e, 'err'));
      for (const w of r.warnings) res.append(el('div', w, 'warn'));
      tr.append(el('td', String(r.line)), el('td', r.text), res);
      rows.append(tr);
    }
    $('report').style.display = 'table';
    const usable = rep.fileErrors.length === 0 && rep.accepted > 0;
    $('btnImport').disabled = !usable || commit;
    $('importMsg').textContent = commit
      ? (rep.committed ? `Geïmporteerd: ${rep.accepted} vragen, ${rep.rejected} overgeslagen.` : 'Niets geïmporteerd.')
      : `${rep.accepted} bruikbaar, ${rep.rejected} met fouten.`;
    if (commit) await load();
  }

  $('btnCheck').addEventListener('click', () => importCsv(false));
  $('btnImport').addEventListener('click', () => importCsv(true));
  $('csv').addEventListener('input', () => { $('btnImport').disabled = true; });
  $('file').addEventListener('change', async e => {
    const f = e.target.files[0];
    if (f) { $('csv').value = await f.text(); $('btnImport').disabled = true; }
  });
  $('filter').addEventListener('input', () => data && render());

  const tabs = $('tabs');
  for (const [id, name] of ROUNDS) {
    const b = el('button', name);
    b.dataset.round = id;
    b.addEventListener('click', () => {
      round = id;
      $('report').style.display = 'none';
      $('importMsg').textContent = '';
      $('btnImport').disabled = true;
      tabs.querySelectorAll('button').forEach(x => x.classList.toggle('active', x === b));
      load();
    });
    tabs.append(b);
  }
  tabs.firstChild.classList.add('active');
  load();
})();
