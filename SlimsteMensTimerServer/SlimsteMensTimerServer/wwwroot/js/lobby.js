/* lobby.js — manages the lobby page */

(function () {
    'use strict';

    // ── State ────────────────────────────────────────────────────────────────

    let sessionId    = null;
    let connection   = null;
    let playerOrder  = []; // [{playerId, playerName}, ...] — display/game order
    let dragSrcIndex = null;

    // ── DOM refs ─────────────────────────────────────────────────────────────

    const landingView   = document.getElementById('landing');
    const lobbyView     = document.getElementById('lobby');
    const btnNewSession = document.getElementById('btnNewSession');
    const btnStartGame  = document.getElementById('btnStartGame');
    const sessionCode   = document.getElementById('sessionCode');
    const qrImage       = document.getElementById('qrImage');
    const qrLink        = document.getElementById('qrLink');
    const playerList    = document.getElementById('playerList');
    const bannerText    = document.getElementById('bannerText');
    const qmRadios      = document.querySelectorAll('input[name="questionMode"]');
    const qmInternal    = document.getElementById('qmInternal');
    const qmHint        = document.getElementById('qmHint');
    const qmPool        = document.getElementById('qmPool');
    const qmReset       = document.getElementById('qmReset');
    const roundBoxes    = [...document.querySelectorAll('#roundSelection input')];
    const roundHint     = document.getElementById('roundHint');
    let   questionMode  = 'PhysicalCards';

    // ── Landing → Create session ─────────────────────────────────────────────

    btnNewSession.addEventListener('click', async () => {
        btnNewSession.disabled = true;
        try {
            const resp = await fetch('/api/sessions', { method: 'POST' });
            if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
            const data = await resp.json();
            sessionId = data.sessionId;
            showLobby(data.sessionId);
        } catch (err) {
            console.error('Failed to create session:', err);
            alert('Kon geen sessie aanmaken. Probeer opnieuw.');
        } finally {
            btnNewSession.disabled = false;
        }
    });

    // ── Lobby: show QR + player list ─────────────────────────────────────────

    function showLobby(id) {
        sessionId = id;
        sessionCode.textContent = id;
        qrImage.src = `/api/sessions/${id}/qr`;
        qrLink.href = `/join/${id}`;
        landingView.style.display = 'none';
        lobbyView.style.display   = 'block';
        connectSignalR(id);
        loadPlayers(id);

        // keep URL in sync so a reload returns to this lobby
        history.replaceState(null, '', `/lobby.html?session=${id}`);
    }

    async function loadPlayers(id) {
        try {
            const resp = await fetch(`/api/sessions/${id}`);
            if (!resp.ok) return;
            const data = await resp.json();

            // Restore the saved drag order if present, otherwise use join order
            const players = Array.isArray(data.players) ? data.players : [];
            if (data.playerOrder && data.playerOrder.length > 0) {
                playerOrder = data.playerOrder
                    .map(pid => players.find(p => p.playerId === pid))
                    .filter(Boolean)
                    .map(p => ({ playerId: p.playerId, playerName: p.playerName }));
            } else {
                playerOrder = players.map(p => ({ playerId: p.playerId, playerName: p.playerName }));
            }

            renderPlayerList();
            updateStartButton();
            applyRoundSelection(data.rounds);
            applyQuestionMode(data.questionMode, data.questionsAvailable);
            loadPoolStatus();
        } catch { /* ignore — SignalR will keep it up to date */ }
    }

    // ── Round selection ──────────────────────────────────────────────────────

    function applyRoundSelection(rounds) {
        if (!Array.isArray(rounds)) return;
        roundBoxes.forEach(b => { b.checked = b.value === 'Finale' || rounds.includes(b.value); });
    }

    roundBoxes.forEach(box => box.addEventListener('change', async () => {
        if (!sessionId) return;
        roundHint.textContent = '';
        try {
            const resp = await fetch(`/api/sessions/${sessionId}/roundselection`, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ rounds: roundBoxes.filter(b => b.checked).map(b => b.value) })
            });
            if (!resp.ok) { roundHint.textContent = 'Kon de keuze niet opslaan.'; await loadPlayers(sessionId); }
            else loadPoolStatus();
        } catch (err) {
            console.error('Failed to save round selection:', err);
            roundHint.textContent = 'Kon de keuze niet opslaan.';
        }
    }));

    // ── Question source switch (fysieke kaartjes / interne vragenlijst) ──────

    function applyQuestionMode(mode, available) {
        if (available !== undefined) {
            qmInternal.disabled = !available;
            qmHint.textContent  = available ? '' : 'Interne vragenlijst niet beschikbaar (vragenbestanden niet gevonden).';
        }
        if (mode) {
            qmRadios.forEach(r => { r.checked = r.value === mode; });
            questionMode = mode;
            // De Galerij and Collectief Geheugen have no physical cards
            const internalOnly = roundBoxes.filter(b => b.value === 'Galerij' || b.value === 'CollectiefGeheugen');
            internalOnly.forEach(b => { b.disabled = mode !== 'Internal'; });
            roundHint.textContent = mode !== 'Internal'
                ? 'De Galerij en Collectief Geheugen kunnen alleen met de interne vragenlijst.' : '';
            loadPoolStatus();
        }
    }

    // Hint: rounds with fewer unused questions than one game needs (information only)
    async function loadPoolStatus() {
        if (questionMode !== 'Internal') {
            qmPool.style.display = 'none';
            qmReset.style.display = 'none';
            return;
        }
        try {
            const resp = await fetch(`/api/questions/status?players=${Math.max(3, playerOrder.length)}`);
            if (!resp.ok) return;
            const st = await resp.json();
            const selected = roundBoxes.filter(b => b.checked && (!b.disabled || b.value === 'Finale')).map(b => b.value);
            const low = st.rounds.filter(r => r.low && selected.includes(r.round));
            qmPool.textContent = low.length
                ? low.map(r => `${r.name}: nog ${r.unused} nieuwe vragen — daarna herhalingen`).join(' · ')
                : '';
            qmPool.style.display = low.length ? 'block' : 'none';
            qmReset.style.display = st.isLocal ? 'inline-block' : 'none';
        } catch { /* ignore: hint only */ }
    }

    qmReset.addEventListener('click', async () => {
        if (!confirm('Alle vragen weer als nieuw beschouwen?')) return;
        try {
            const resp = await fetch('/api/questions/reset', { method: 'POST' });
            qmHint.textContent = resp.ok ? 'Gebruikte vragen gewist.' : 'Wissen is alleen mogelijk vanaf de hostcomputer.';
        } catch { qmHint.textContent = 'Wissen mislukt.'; }
        loadPoolStatus();
    });

    qmRadios.forEach(r => r.addEventListener('change', async () => {
        if (!r.checked || !sessionId) return;
        try {
            const resp = await fetch(`/api/sessions/${sessionId}/questionmode`, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ mode: r.value })
            });
            if (!resp.ok) { qmHint.textContent = 'Kon de keuze niet opslaan.'; await loadPlayers(sessionId); }
        } catch (err) {
            console.error('Failed to set question mode:', err);
        }
    }));

    // ── Player list rendering ────────────────────────────────────────────────

    function renderPlayerList() {
        playerList.innerHTML = '';

        if (playerOrder.length === 0) {
            const li = document.createElement('li');
            li.className = 'empty-hint';
            li.textContent = 'Wacht op spelers…';
            playerList.appendChild(li);
            return;
        }

        playerOrder.forEach((player, index) => {
            const li = document.createElement('li');
            li.className = 'player-item';
            li.id        = `player-${player.playerId}`;
            li.draggable = true;
            li.dataset.index = index;

            const nameSpan = document.createElement('span');
            nameSpan.textContent = player.playerName;
            li.appendChild(nameSpan);

            if (index === playerOrder.length - 1) {
                const badge = document.createElement('span');
                badge.className   = 'quizmaster-badge';
                badge.textContent = 'Quizmaster';
                li.appendChild(badge);
            }

            li.addEventListener('dragstart',  onDragStart);
            li.addEventListener('dragover',   onDragOver);
            li.addEventListener('dragleave',  onDragLeave);
            li.addEventListener('drop',       onDrop);
            li.addEventListener('dragend',    onDragEnd);

            playerList.appendChild(li);
        });
    }

    // ── Drag-and-drop handlers ───────────────────────────────────────────────

    function onDragStart(e) {
        dragSrcIndex = parseInt(e.currentTarget.dataset.index);
        e.dataTransfer.effectAllowed = 'move';
    }

    function onDragOver(e) {
        e.preventDefault();
        e.dataTransfer.dropEffect = 'move';
        e.currentTarget.classList.add('drag-over');
    }

    function onDragLeave(e) {
        e.currentTarget.classList.remove('drag-over');
    }

    function onDrop(e) {
        e.preventDefault();
        e.currentTarget.classList.remove('drag-over');
        const targetIndex = parseInt(e.currentTarget.dataset.index);
        if (dragSrcIndex === null || dragSrcIndex === targetIndex) return;

        const moved = playerOrder.splice(dragSrcIndex, 1)[0];
        playerOrder.splice(targetIndex, 0, moved);
        dragSrcIndex = null;
        renderPlayerList();
        putPlayerOrder();
    }

    function onDragEnd(e) {
        e.currentTarget.classList.remove('drag-over');
        dragSrcIndex = null;
    }

    async function putPlayerOrder() {
        if (!sessionId) return;
        try {
            await fetch(`/api/sessions/${sessionId}/playerorder`, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ order: playerOrder.map(p => p.playerId) })
            });
        } catch (err) {
            console.error('Failed to save player order:', err);
        }
    }

    // ── Start button state ───────────────────────────────────────────────────

    function updateStartButton() {
        const count = playerOrder.length;
        btnStartGame.disabled = count < 3;

        let hint = document.getElementById('startHint');
        if (count > 0 && count < 3) {
            if (!hint) {
                hint = document.createElement('p');
                hint.id        = 'startHint';
                hint.className = 'start-hint';
                btnStartGame.insertAdjacentElement('afterend', hint);
            }
            hint.textContent = `Minimaal 3 spelers nodig (${count} van 3)`;
        } else if (hint) {
            hint.remove();
        }
    }

    // ── Start game ───────────────────────────────────────────────────────────

    btnStartGame.addEventListener('click', async () => {
        btnStartGame.disabled = true;
        try {
            const resp = await fetch(`/api/sessions/${sessionId}/start`, { method: 'POST' });
            if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
            // GameStarted event will navigate — but navigate directly too as fallback
            window.location.href = `/scoreboard.html?session=${sessionId}`;
        } catch (err) {
            console.error('Failed to start session:', err);
            btnStartGame.disabled = false;
        }
    });

    // ── SignalR ──────────────────────────────────────────────────────────────

    function connectSignalR(id) {
        connection = new signalR.HubConnectionBuilder()
            .withUrl('/gamehub')
            .withAutomaticReconnect()
            .build();

        connection.on('PlayerJoined', (playerId, playerName) => {
            if (!playerOrder.find(p => p.playerId === playerId)) {
                playerOrder.push({ playerId, playerName });
                renderPlayerList();
                updateStartButton();
                loadPoolStatus();
                // Persist the new join-order addition to the server
                putPlayerOrder();
            }
        });

        connection.on('QuestionModeChanged', mode => applyQuestionMode(mode));

        connection.on('GameStarted', () => {
            window.location.href = `/scoreboard.html?session=${id}`;
        });

        connection.on('GameEnded', showSessionEnded);

        keepConnected(connection, id, () => resync(id));
    }

    function showSessionEnded() {
        bannerText.textContent = 'Sessie beëindigd.';
        bannerText.closest('.banner').style.display = 'block';
        btnStartGame.disabled = true;
    }

    async function resync(id) {
        const resp = await fetch(`/api/sessions/${id}`);
        if (resp.status === 404) { showSessionEnded(); return; }
        if (!resp.ok) return;
        if ((await resp.json()).state === 'Active') window.location.href = `/scoreboard.html?session=${id}`;
        else await loadPlayers(id);
    }

    // ── On page load: check for ?session= query param ────────────────────────

    const params = new URLSearchParams(window.location.search);
    const existingSession = params.get('session');
    if (existingSession) {
        showLobby(existingSession);
    }

}());
