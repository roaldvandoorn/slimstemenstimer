(() => {
  const ROUNDS = [
    ['round369', '3-6-9'], ['opendeur', 'Open Deur'], ['puzzel', 'Puzzel'],
    ['ingelijst', 'Ingelijst'], ['collectiefgeheugen', 'Collectief Geheugen'], ['finale', 'Finale'],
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

  // Rows of hand-placed files that were not loaded; a copy is kept before such a file is rewritten
  function showSkipped(skipped) {
    const box = $('skipped');
    box.style.display = skipped.length ? 'block' : 'none';
    box.textContent = skipped.length
      ? 'Niet geladen uit eigen vragenbestanden (bij een wijziging blijft een .bak-kopie bewaard):\n'
        + skipped.map(s => `${s.file}${s.line ? ` regel ${s.line}` : ''}: ${s.errors}`).join('\n')
      : '';
  }

  async function load() {
    const resp = await fetch(`/api/questions/bank/${round}`);
    if (resp.status === 403) return denied();
    data = await resp.json();
    render();
  }

  // number of active questions per topic (a question counts once per topic it carries)
  function renderTopics() {
    const counts = new Map(TOPICS.map(t => [t, 0]));
    let none = 0, active = 0;
    showSkipped(data.skipped || []);
    for (const q of data.questions) {
      if (q.disabled) continue;
      active++;
      const own = new Set(q.topics.flat());
      if (own.size === 0) none++;
      for (const t of own) counts.set(t, (counts.get(t) || 0) + 1);
    }
    $('topicSummary').textContent = none ? `(${none} van ${active} vragen zonder onderwerp)` : '';
    const rows = $('topicRows');
    rows.replaceChildren();
    for (const [t, n] of counts) {
      const tr = el('tr');
      tr.append(el('td', t), el('td', String(n)));
      rows.append(tr);
    }
    const tr = el('tr');
    tr.append(el('td', 'zonder onderwerp'), el('td', String(none)));
    rows.append(tr);
  }

  function render() {
    const f = $('filter').value.trim().toLowerCase();
    $('summary').textContent =
      `${data.total} actieve vragen, ${data.unused} nog niet gebruikt` +
      (data.questions.length !== data.total ? ` (${data.questions.length - data.total} uitgeschakeld)` : '');
    $('exportLink').href = `/api/questions/bank/${round}/export`;
    renderTopics();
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
      const topics = round === 'puzzel'
        ? q.topics.map(g => g.join(', ')).filter(Boolean).join(' | ')
        : (q.topics[0] || []).join(', ');
      tr.append(td0, el('td', q.text), el('td', answers), el('td', topics),
                el('td', q.origin === 'seed' ? 'ingebouwd' : q.origin),
                el('td', q.used ? 'ja' : ''));
      const tdA = el('td');
      const bEdit = el('button', 'Bewerk', 'btn-s');
      bEdit.addEventListener('click', () => openForm(q));
      tdA.append(bEdit);
      tr.append(tdA);
      body.append(tr);
    }
  }


  // ── form (create / edit one question) ─────────────────────────────────────
  const TOPICS = ['geschiedenis', 'aardrijkskunde', 'natuur', 'wetenschap', 'techniek', 'taal', 'sport',
    'muziek', 'film/tv', 'literatuur', 'kunst', 'religie/mythologie', 'eten en drinken',
    'cultuur', 'Nederland en België', 'wereld'];
  const ANSWERS = { round369: 1, opendeur: 4, finale: 5, ingelijst: 10, collectiefgeheugen: 5 };
  let editing = null;         // the question being edited (null = new)
  let inputs = [];            // answer/concept inputs in column order (without the question text)
  let textInput = null;
  let topicBoxes = [];        // one array of checkboxes per topic group (Puzzel: 3, else 1)
  let valTimer = null;

  function topicChips(selected) {
    const wrap = el('div', undefined, 'chips');
    const boxes = [];
    for (const t of TOPICS) {
      const lab = el('label');
      const cb = document.createElement('input');
      cb.type = 'checkbox'; cb.value = t; cb.checked = selected.includes(t);
      cb.addEventListener('change', scheduleValidate);
      lab.append(cb, ' ' + t);
      wrap.append(lab);
      boxes.push(cb);
    }
    topicBoxes.push(boxes);
    return wrap;
  }

  function field(parent, label, value, multiline) {
    const l = el('label', label);
    const i = document.createElement(multiline ? 'textarea' : 'input');
    if (!multiline) i.type = 'text';
    i.value = value || '';
    i.addEventListener('input', scheduleValidate);
    parent.append(l, i);
    return i;
  }

  function openForm(q) {
    editing = q || null;
    inputs = []; topicBoxes = []; textInput = null;
    const body = $('formBody');
    body.replaceChildren();
    $('formTitle').textContent = q ? 'Vraag bewerken' : 'Nieuwe vraag';
    $('formNote').textContent = q && q.origin === 'seed'
      ? 'Dit is een ingebouwde vraag: opslaan maakt een gewijzigde kopie en zet het origineel uit. Verwijder de kopie en zet het origineel weer aan om terug te gaan.'
      : '';
    const topics = (q && q.topics) || [];

    if (round === 'puzzel') {
      body.append(el('div', q ? q.text : 'Puzzel: het nummer wordt automatisch bepaald.', 'muted'));
      for (let g = 0; g < 3; g++) {
        const fs = el('fieldset');
        fs.append(el('legend', `Groep ${g + 1}`));
        const grid = el('div', undefined, 'form-grid');
        inputs.push(field(grid, 'Trefwoord', q ? q.answers[g] : ''));
        for (let c = 0; c < 4; c++) inputs.push(field(grid, `Begrip ${c + 1}`, q ? q.concepts[g * 4 + c] : ''));
        fs.append(grid, el('div', 'Onderwerpen (optioneel):', 'muted'), topicChips(topics[g] || []));
        body.append(fs);
      }
    } else {
      const grid = el('div', undefined, 'form-grid');
      const story = round === 'collectiefgeheugen';
      textInput = field(grid, story ? 'Verhaal' : 'Vraag', q ? q.text : '', story);
      const n = ANSWERS[round];
      for (let a = 0; a < n; a++) inputs.push(field(grid, n === 1 ? 'Antwoord' : `Antwoord ${a + 1}`, q ? q.answers[a] : ''));
      body.append(grid, el('div', 'Onderwerpen (optioneel):', 'muted'), topicChips(topics[0] || []));
    }
    $('btnSort').style.display = round === 'ingelijst' ? 'inline-block' : 'none';
    $('btnDelete').style.display = q && q.origin !== 'seed' ? 'inline-block' : 'none';
    $('btnSave').disabled = true;
    $('formReport').replaceChildren();
    $('formPanel').style.display = 'block';
    $('formPanel').scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    scheduleValidate();
  }

  function closeForm() { $('formPanel').style.display = 'none'; editing = null; }

  function collect() {
    const fields = round === 'puzzel' ? [''] : [textInput.value.trim()];
    for (const i of inputs) fields.push(i.value.trim());
    const topics = topicBoxes.map(b => b.filter(c => c.checked).map(c => c.value));
    return { fields, topics, key: editing ? editing.key : null };
  }

  function showReport(rep) {
    const box = $('formReport');
    box.replaceChildren();
    for (const e of rep.errors) box.append(el('div', e, 'err'));
    for (const w of rep.warnings) box.append(el('div', w, 'warn'));
    if (rep.ok && !rep.warnings.length) box.append(el('div', 'Controle: OK', 'ok'));
  }

  function scheduleValidate() {
    $('btnSave').disabled = true;
    clearTimeout(valTimer);
    valTimer = setTimeout(async () => {
      const body = collect();
      if (body.fields.slice(round === 'puzzel' ? 1 : 0).some(f => f === '')) {
        $('formReport').replaceChildren(el('div', 'Vul alle velden in.', 'muted'));
        return;
      }
      const resp = await fetch(`/api/questions/bank/${round}/validate`, {
        method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body),
      });
      if (resp.status === 403) return denied();
      const rep = await resp.json();
      showReport(rep);
      $('btnSave').disabled = !rep.ok;
    }, 300);
  }

  $('btnNew').addEventListener('click', () => openForm(null));
  $('btnCancel').addEventListener('click', closeForm);
  $('btnSort').addEventListener('click', () => {
    const vals = inputs.map(i => i.value.trim());
    vals.sort((a, b) => { const x = a.split(' / ')[0].toLowerCase(), y = b.split(' / ')[0].toLowerCase(); return x < y ? -1 : x > y ? 1 : 0; });
    inputs.forEach((i, n) => { i.value = vals[n]; });
    scheduleValidate();
  });
  $('btnSave').addEventListener('click', async () => {
    const body = collect();
    const url = editing ? `/api/questions/bank/${round}/${editing.key}` : `/api/questions/bank/${round}`;
    const resp = await fetch(url, {
      method: editing ? 'PUT' : 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body),
    });
    if (resp.status === 403) return denied();
    const rep = await resp.json();
    if (resp.ok) { closeForm(); $('listMsg').textContent = 'Vraag opgeslagen.'; await load(); }
    else showReport(rep.report || { errors: ['Opslaan mislukt.'], warnings: [], ok: false });
  });
  $('btnDelete').addEventListener('click', async () => {
    if (!editing || !confirm('Deze vraag definitief verwijderen?')) return;
    const resp = await fetch(`/api/questions/bank/${round}/${editing.key}`, { method: 'DELETE' });
    if (resp.ok) { closeForm(); $('listMsg').textContent = 'Vraag verwijderd.'; await load(); }
    else $('formReport').replaceChildren(el('div', 'Verwijderen niet mogelijk.', 'err'));
  });

  // ── reset "used" ──────────────────────────────────────────────────────────
  $('btnResetRound').addEventListener('click', async () => {
    if (!confirm('Alle vragen van deze ronde weer als nieuw beschouwen?')) return;
    const resp = await fetch(`/api/questions/bank/${round}/reset-used`, { method: 'POST' });
    if (resp.status === 403) return denied();
    $('listMsg').textContent = 'Gebruikt-markering van deze ronde gewist.';
    await load();
  });
  $('btnResetAll').addEventListener('click', async () => {
    if (!confirm('Alle vragen van alle rondes weer als nieuw beschouwen?')) return;
    const resp = await fetch('/api/questions/reset', { method: 'POST' });
    if (resp.status === 403) return denied();
    $('listMsg').textContent = 'Gebruikt-markering van alle rondes gewist.';
    await load();
  });

  // ── import ─────────────────────────────────────────────────────────────
  let topicsText = '';
  async function importCsv(commit) {
    const text = $('csv').value;
    if (!text.trim()) { $('importMsg').textContent = 'Geen CSV opgegeven.'; return; }
    const resp = await fetch(`/api/questions/bank/${round}/import?commit=${commit}`, topicsText.trim()
      ? { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ csv: text, topics: topicsText }) }
      : { method: 'POST', headers: { 'Content-Type': 'text/plain; charset=utf-8' }, body: text });
    if (resp.status === 403) return denied();
    const rep = await resp.json();
    const rows = $('reportRows');
    rows.replaceChildren();
    for (const e of rep.fileErrors) {
      const tr = el('tr'); tr.append(el('td', '—'), el('td', 'Bestand'), el('td', e, 'err')); rows.append(tr);
    }
    for (const w of rep.fileWarnings || []) {
      const tr = el('tr'); tr.append(el('td', '—'), el('td', 'Bestand'), el('td', w, 'warn')); rows.append(tr);
    }
    for (const r of rep.rows) {
      const tr = el('tr');
      const res = el('td');
      if (r.ok && !r.warnings.length) res.append(el('span', 'OK', 'ok'));
      if (r.ok && r.topics && r.topics.length) res.append(el('div', 'onderwerpen: ' + r.topics.join(', '), 'muted'));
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
  $('topicsFile').addEventListener('change', async e => {
    const f = e.target.files[0];
    topicsText = f ? await f.text() : '';
    $('btnImport').disabled = true;
  });
  $('filter').addEventListener('input', () => data && render());

  const tabs = $('tabs');
  for (const [id, name] of ROUNDS) {
    const b = el('button', name);
    b.dataset.round = id;
    b.addEventListener('click', () => {
      round = id;
      closeForm();
      $('listMsg').textContent = '';
      $('report').style.display = 'none';
      $('importMsg').textContent = '';
      $('btnImport').disabled = true;
      topicsText = '';
      $('topicsFile').value = '';
      tabs.querySelectorAll('button').forEach(x => x.classList.toggle('active', x === b));
      load();
    });
    tabs.append(b);
  }
  tabs.firstChild.classList.add('active');
  load();
})();
