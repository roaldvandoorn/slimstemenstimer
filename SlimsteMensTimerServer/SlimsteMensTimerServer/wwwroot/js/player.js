/* player.js — browser-based player client */

(function () {
    'use strict';

    // ── Constants ────────────────────────────────────────────────────────────

    const HEARTBEAT_MS  = 15000;
    const SCORE_MIN     = 0;
    const SCORE_MAX     = 1000;
    const SCORE_STEP    = 20;    // until the round says otherwise (pointsPerAnswer)
    const SCORE_DEFAULT = 60;

    // ── State ────────────────────────────────────────────────────────────────

    const params    = new URLSearchParams(window.location.search);
    const sessionId = params.get('session');

    let playerId          = null;
    let score             = SCORE_DEFAULT;
    let timerRunning      = false;
    let timerInterval     = null;

    // Candidate's clock: 'ready' (Start) → 'running' (Stop) → 'stopped' (Hervatten; the quizmaster
    // or the scoreboard moves the game on, never the candidate)
    let turnPhase    = 'ready';
    let turnKey      = '';      // which turn the phase belongs to; '' = not my turn
    let lockedUntil  = 0;       // ignore a second tap right after a button changed
    const TAP_LOCK_MS = 700;
    let heartbeatInterval = null;
    let gameEnded         = false;
    let hubConnection     = null;

    let currentContext = null;  // last RoundContext from server
    let currentRole    = null;  // 'candidate' | 'quizmaster' | 'other' | 'finalist-active' | 'finalist-inactive'
    let currentRound   = 'None';

    // Internal question mode (quizmaster only): answers of the current question
    let quizmasterAnswers = null;   // string[] | null
    let answersKey        = '';     // which question the cached answers belong to
    let galleryTask       = '';     // De Galerij: what the candidate should name (quizmaster only)

    // ── DOM refs ─────────────────────────────────────────────────────────────

    const joinView  = document.getElementById('joinView');
    const waitView  = document.getElementById('waitView');
    const gameView  = document.getElementById('gameView');

    const nameInput = document.getElementById('nameInput');
    const btnJoin   = document.getElementById('btnJoin');
    const joinError = document.getElementById('joinError');

    const ownNameEl  = document.getElementById('ownName');
    const ownScoreEl = document.getElementById('ownScore');
    const gameBanner = document.getElementById('gameBanner');

    const btnStart   = document.getElementById('btnStart');
    const btnMinus   = document.getElementById('btnMinus');
    const btnPlus    = document.getElementById('btnPlus');
    const btnReset   = document.getElementById('btnReset');
    const btnResume  = document.getElementById('btnResume');
    const btnContinue = document.getElementById('btnContinue');
    const btnVolgende = document.getElementById('btnVolgende');
    const resumePanel    = document.getElementById('resumePanel');
    const continuePanel  = document.getElementById('continuePanel');
    const answerControls = document.getElementById('answerControls');
    const turnHint       = document.getElementById('turnHint');
    const ingelijstPanel = document.getElementById('ingelijstPanel');
    const volgendePanel  = document.getElementById('volgendePanel');

    const btnPlayerCorrect = document.getElementById('btnPlayerCorrect');
    const btnPlayerWrong   = document.getElementById('btnPlayerWrong');
    const roleIndicator    = document.getElementById('roleIndicator');

    const galleryPicture = document.getElementById('galleryPicture');
    const questionBox    = document.getElementById('questionBox');
    const questionTextEl = document.getElementById('questionText');
    const conceptGrid    = document.getElementById('conceptGrid');
    const revealedList   = document.getElementById('revealedList');
    const answersPanel   = document.getElementById('answersPanel');
    const galleryTaskEl  = document.getElementById('galleryTask');
    const answer369El    = document.getElementById('answer369');

    const othersSidebar = document.getElementById('othersSidebar');
    const othersBottom  = document.getElementById('othersBottom');

    // ── Guard ────────────────────────────────────────────────────────────────

    if (!sessionId) {
        window.location.href = '/lobby.html';
        return;
    }

    // ── Identity persistence ─────────────────────────────────────────────────

    const STORAGE_KEY = `player-${sessionId}`;

    function saveIdentity(pid, name) {
        sessionStorage.setItem(STORAGE_KEY, JSON.stringify({ playerId: pid, playerName: name }));
    }

    function clearIdentity() { sessionStorage.removeItem(STORAGE_KEY); }

    function loadIdentity() {
        try { return JSON.parse(sessionStorage.getItem(STORAGE_KEY)); }
        catch { return null; }
    }

    // ── View helpers ──────────────────────────────────────────────────────────

    function showView(view) {
        [joinView, waitView, gameView].forEach(v => v.style.display = 'none');
        if (view === gameView) gameView.style.removeProperty('display');
        else view.style.display = 'block';
        document.body.classList.toggle('playing', view === gameView);
    }

    // The ± buttons step with the value of a correct answer in the current round
    const scoreStep = () => (currentContext && currentContext.pointsPerAnswer) || SCORE_STEP;

    // Query string that ties an answer to the question on screen (a late tap gets 409)
    const forQuestion = () => `?questionIndex=${currentContext.questionIndex}`;

    // ── Role system ───────────────────────────────────────────────────────────

    function deriveRole(ctx) {
        if (!ctx || ctx.round === 'None') return null;

        // Round369 is over when all 15 questions have been played
        if (ctx.round === 'Round369' && ctx.questionIndex > 15) return null;

        // OpenDeur / Puzzel / Ingelijst are over once the last question has been finished
        if (ctx.roundComplete) return null;

        if (ctx.round === 'Finale') {
            if (Array.isArray(ctx.finalistIds) && ctx.finalistIds.includes(playerId)) {
                return ctx.candidateId === playerId ? 'finalist-active' : 'finalist-inactive';
            }
            if (ctx.quizmasterId === playerId) return 'quizmaster';
            return 'other';
        }

        if (ctx.candidateId  === playerId) return 'candidate';
        if (ctx.quizmasterId === playerId) return 'quizmaster';
        return 'other';
    }

    // Re-applies the controls for the current role. Used after an answer request instead of
    // blindly re-enabling a button: the server's RoundChanged/TurnAdvanced event may already
    // have moved the role to another player while the request was in flight.
    function refreshControls() {
        setRole(currentContext ? deriveRole(currentContext) : currentRole, currentRound);
    }

    // ── Internal question mode: question text, concepts, quizmaster answers ──

    function isInternal() {
        return !!currentContext && currentContext.questionMode === 'Internal';
    }

    function renderQuestion() {
        const ctx = currentContext;
        const show = isInternal() && !!ctx.questionText && currentRole !== null;
        questionBox.style.display = show ? 'block' : 'none';
        if (!show) return;

        // "Puzzel 12" is only a number; say what to do instead
        questionTextEl.textContent = ctx.round === 'Puzzel' && /^Puzzel \d+$/.test(ctx.questionText)
            ? 'Zoek de drie verbanden' : ctx.questionText;
        // Collectief Geheugen: only the quizmaster keeps the story, the others read the scoreboard
        const isStory = ctx.round === 'CollectiefGeheugen';
        questionTextEl.classList.toggle('story', isStory);
        document.body.classList.toggle('story-round', isStory && currentRole === 'quizmaster');
        questionTextEl.style.display = isStory && currentRole !== 'quizmaster' ? 'none' : '';

        const concepts = Array.isArray(ctx.concepts) ? ctx.concepts : [];
        conceptGrid.style.display = concepts.length ? 'grid' : 'none';
        conceptGrid.innerHTML = '';
        concepts.forEach((c, i) => {
            const cell = document.createElement('div');
            const g = ctx.conceptGroups ? ctx.conceptGroups[i] : -1;
            cell.className = 'concept' + (g >= 0 ? ` group-${g}` : '');
            cell.textContent = c;
            conceptGrid.appendChild(cell);
        });

        // Correct answers revealed so far (the quizmaster sees them on the tiles instead)
        const revealed = (ctx.revealedAnswers || []).filter(a => a);
        revealedList.textContent = currentRole !== 'quizmaster' && currentRound !== 'Round369' && revealed.length
            ? 'Goed: ' + revealed.join(' \u00b7 ') : '';
    }

    // De Galerij: pictures are still being shown, one at a time
    function inSlideshow() {
        return !!currentContext && currentContext.round === 'Galerij'
            && currentContext.slide < 8 && !currentContext.roundComplete && !currentContext.questionClosed;
    }

    const preloaded = new Set();
    function renderPicture() {
        const ctx = currentContext;
        const pictures = (ctx && ctx.round === 'Galerij' && ctx.pictures) || [];
        pictures.filter(url => !preloaded.has(url)).forEach(url => { preloaded.add(url); new Image().src = url; });
        const url = inSlideshow() && currentRole !== null ? pictures[ctx.slide] : undefined;
        if (url && galleryPicture.getAttribute('src') !== url) galleryPicture.src = url;
        galleryPicture.style.display = url ? 'block' : 'none';
    }

    // Fetches the full answers for the quizmaster (once per question) and renders them.
    async function syncAnswers() {
        if (!isInternal() || currentRole !== 'quizmaster' || !currentContext) {
            quizmasterAnswers = null; answersKey = '';
            galleryTask = ''; galleryTaskEl.textContent = '';
            return;
        }
        // Round369: the quizmaster's own attempt is a separate question under the same index
        const key = `${currentContext.round}:${currentContext.questionIndex}:${currentContext.quizmasterAttempt ? 'q' : ''}:${currentContext.draw}`;
        if (key !== answersKey) {
            answersKey = key;
            quizmasterAnswers = null;
            galleryTask = '';
            renderAnswers();
            try {
                const resp = await fetch(`/api/sessions/${sessionId}/rounds/answers?playerId=${encodeURIComponent(playerId)}`);
                if (!resp.ok) { answersKey = ''; return; }
                const data = await resp.json();
                if (key !== answersKey) return;    // moved on while waiting
                quizmasterAnswers = data.answers || [];
                galleryTask = data.instruction || '';
            } catch (err) {
                console.error('answers failed:', err);
                answersKey = '';
                return;
            }
        }
        renderAnswers();
    }

    function renderAnswers() {
        answersPanel.innerHTML = '';
        answer369El.textContent = '';
        galleryTaskEl.textContent = '';
        const answers = quizmasterAnswers;
        if (!answers || !currentContext) return;
        if (currentRound === 'Galerij' && galleryTask) galleryTaskEl.textContent = 'Opdracht: ' + galleryTask;

        // De Galerij slideshow: only the answer that belongs to the picture on screen
        if (inSlideshow()) {
            const slide = currentContext.slide;
            if (slide >= 0) answer369El.textContent = 'Antwoord: ' + (answers[slide] || '');
            return;
        }

        if (currentRound === 'Round369') {
            answer369El.textContent = 'Antwoord: ' + (answers[0] || '');
            return;
        }
        answersPanel.classList.toggle('two-cols', answers.length > 5);
        answers.forEach((text, i) => {
            const btn = document.createElement('button');
            const marked = !!(currentContext.answerTiles && currentContext.answerTiles[i]);
            btn.className = 'btn answer-tile' + (marked ? ' correct' : '');
            btn.disabled = marked;
            btn.textContent = `${i + 1}. ${text}`;
            btn.addEventListener('click', async () => {
                if (btn.disabled) return;
                btn.disabled = true;
                try {
                    const resp = await fetch(
                        `/api/sessions/${sessionId}/rounds/marktile/${i}${forQuestion()}`, { method: 'POST' });
                    if (!resp.ok) { renderAnswers(); return; }
                    if (hubConnection) hubConnection.invoke('BroadcastAnswerSound', sessionId, 'correct').catch(() => {});
                } catch (err) {
                    console.error('marktile failed:', err);
                    btn.disabled = false;
                }
            });
            answersPanel.appendChild(btn);
        });
    }

    // After every context change (join, RoundChanged, TurnAdvanced, QuestionAdvanced, TileMarked)
    function onContextUpdated() {
        renderPicture();
        renderQuestion();
        syncAnswers();
    }

    function setRole(role, round) {
        currentRole  = role;
        currentRound = round || 'None';

        const inRound = role !== null && currentRound !== 'None';

        // + / - are available so players can correct scores at any time
        // (Finale: only -, points never go up)
        btnMinus.textContent = `\u2212${scoreStep()}`;
        btnPlus.textContent  = `+${scoreStep()}`;
        let minusEn   = true;
        let plusEn    = currentRound !== 'Finale';   // Finale: points are never added
        let startEn   = !inRound;
        let correctEn = !inRound;
        let wrongEn   = !inRound;
        let resetEn   = !inRound;
        let showIng   = false;
        let showVolg  = false;

        if (inRound) {
            switch (role) {
                case 'candidate':
                    if (currentRound !== 'Round369') startEn = true;
                    break;

                case 'quizmaster':
                    if (currentRound === 'Ingelijst') {
                        showIng = true;
                    } else {
                        correctEn = true;
                        wrongEn   = true;
                    }
                    // "Volgende speler": the quizmaster passes the turn on (3-6-9 uses the cross)
                    showVolg = currentRound !== 'Round369';
                    break;

                case 'finalist-active':
                    startEn = true;
                    break;

                // 'finalist-inactive' and 'other': only +20/-20 (already true)
            }
        }

        // Internal question mode: the quizmaster taps the real answer tiles (OpenDeur, Puzzel,
        // Ingelijst, Finale) instead of the sequential check button / numbered Ingelijst tiles.
        const internal     = isInternal();
        const showAnsPanel = internal && inRound && role === 'quizmaster' && currentRound !== 'Round369';
        if (showAnsPanel) {
            correctEn = false;
            showIng   = false;
        }
        // De Galerij slideshow: the quizmaster judges one picture at a time: "Goed" or "Volgende"
        const slides = inRound && inSlideshow();
        if (slides && role === 'quizmaster') {
            correctEn = currentContext.slide >= 0;
            wrongEn   = false;
            showVolg  = currentContext.slide >= 0;
        }
        btnVolgende.textContent = slides ? 'Volgende' : 'Volgende speler';
        // Review step: the question is over, nobody's turn until "Volgende vraag / ronde"
        const closed = inRound && !!currentContext && !!currentContext.questionClosed;
        if (closed) {
            startEn = correctEn = wrongEn = showIng = showVolg = false;
        }
        const showContinue = closed && role === 'quizmaster';
        if (showContinue && continuePanel.style.display === 'none') {
            lockedUntil = Date.now() + TAP_LOCK_MS;
            btnContinue.disabled = false;
        }
        btnContinue.textContent = currentContext && currentContext.lastOfRound
            ? 'Volgende ronde' : 'Volgende vraag';
        continuePanel.style.display = showContinue ? 'block' : 'none';
        turnHint.textContent = closed && role !== 'quizmaster'
            ? 'Vraag afgelopen \u2014 kijk op het scorebord' : '';

        answersPanel.style.display = showAnsPanel && !slides ? 'grid' : 'none';
        answer369El.style.display  = (internal && inRound && role === 'quizmaster'
                                      && (currentRound === 'Round369' || slides)) ? 'block' : 'none';

        // Role indicator (shown for candidate and quizmaster only)
        const ROLE_LABELS = {
            'candidate':         'Kandidaat',
            'quizmaster':        'Quizmaster',
            'finalist-active':   'Finalist',
            'finalist-inactive': 'Finalist',
        };
        roleIndicator.textContent = (role && ROLE_LABELS[role]) || '';
        roleIndicator.className   = 'player-role-indicator' + (role === 'quizmaster' ? ' quizmaster' : '');

        // Stop a running timer if the player's role no longer allows Start/Stop
        if (!startEn && timerRunning) stopTimer();

        // A new turn starts with "Start" again
        const key = inRound && startEn
            ? `${currentRound}:${currentContext.questionIndex}:${currentContext.candidateId}` : '';
        if (key !== turnKey) {
            turnKey   = key;
            turnPhase = timerRunning ? 'running' : 'ready';
        }

        btnMinus.disabled         = !minusEn;
        btnPlus.disabled          = !plusEn;
        btnStart.disabled         = !startEn;
        btnPlayerCorrect.disabled = !correctEn;
        btnPlayerWrong.disabled   = !wrongEn;
        btnReset.disabled         = !resetEn;

        // Buttons that do not apply to this role are not shown
        btnStart.style.display         = startEn ? '' : 'none';
        btnReset.style.display         = resetEn ? '' : 'none';
        answerControls.style.display   = correctEn || wrongEn ? '' : 'none';
        btnPlayerCorrect.style.display = correctEn ? '' : 'none';
        btnPlayerWrong.style.display   = wrongEn ? '' : 'none';
        renderTurnButton();

        volgendePanel.style.display  = showVolg ? 'block' : 'none';
        btnVolgende.disabled         = false;   // fresh state for every role/question update
        ingelijstPanel.style.display = showIng  ? 'block' : 'none';
    }

    // ── Candidate's button ───────────────────────────────────────────────────

    function renderTurnButton() {
        const label = turnPhase === 'running' ? '\u25a0 Stop' : '\u25b6 Start';
        if (btnStart.textContent !== label) {
            btnStart.textContent = label;
            lockedUntil = Date.now() + TAP_LOCK_MS;
        }
        // Clock stopped: nothing left to tap but Hervatten. The button keeps its space.
        const waiting = turnKey !== '' && turnPhase === 'stopped';
        // De Galerij: no stop or pause while the pictures come by
        const watching = turnKey !== '' && turnPhase === 'running' && inSlideshow();
        btnStart.style.visibility = waiting || watching ? 'hidden' : '';
        if (turnKey !== '') turnHint.textContent = waiting ? 'De quizmaster geeft de beurt door' : '';
        // No resume in the Finale: it would give free thinking time
        const canResume = turnKey !== '' && turnPhase === 'stopped'
                       && currentRound !== 'Finale' && score > 0;
        // The space stays reserved during the turn, so the main button does not jump
        resumePanel.style.display  = turnKey !== '' && currentRound !== 'Finale' ? 'block' : 'none';
        btnResume.style.visibility = canResume ? '' : 'hidden';
    }

    // ── Ingelijst tiles ───────────────────────────────────────────────────────

    document.querySelectorAll('.ingelijst-tile').forEach(btn => {
        btn.addEventListener('click', async () => {
            if (btn.disabled || btn.classList.contains('correct')) return;
            const tileIndex = parseInt(btn.dataset.tile);
            btn.classList.add('correct');
            btn.disabled = true;
            try {
                const resp = await fetch(
                    `/api/sessions/${sessionId}/rounds/marktile/${tileIndex}${forQuestion()}`,
                    { method: 'POST' });
                if (!resp.ok) syncIngelijstTiles(currentContext.answerTiles);
            } catch (err) {
                console.error('marktile failed:', err);
            }
        });
    });

    function syncIngelijstTiles(answerTiles) {
        document.querySelectorAll('.ingelijst-tile').forEach(btn => {
            const i = parseInt(btn.dataset.tile);
            const marked = Array.isArray(answerTiles) && answerTiles[i];
            btn.classList.toggle('correct', marked);
            btn.disabled = marked;
        });
    }

    // ── Join flow ─────────────────────────────────────────────────────────────

    btnJoin.addEventListener('click', joinSession);
    nameInput.addEventListener('keydown', e => { if (e.key === 'Enter') joinSession(); });

    async function joinSession() {
        const name = nameInput.value.trim();
        if (!name) { joinError.textContent = 'Vul je naam in.'; return; }

        btnJoin.disabled = true;
        joinError.textContent = '';

        try {
            const resp = await fetch(`/api/sessions/${sessionId}/players`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ playerName: name })
            });

            if (resp.status === 409) { joinError.textContent = 'Naam al in gebruik of sessie is vol.'; return; }
            if (resp.status === 422) { joinError.textContent = 'Dit spel is al afgelopen.'; return; }
            if (resp.status === 404) { joinError.textContent = 'Sessie niet gevonden.'; return; }
            if (!resp.ok)            { joinError.textContent = `Aanmelden mislukt (${resp.status}).`; return; }

            const data = await resp.json();
            playerId = data.playerId;
            score    = data.score;

            ownNameEl.textContent = name;
            updateOwnScore(score);
            saveIdentity(playerId, name);
            startHeartbeat();

            const sessResp = await fetch(`/api/sessions/${sessionId}`);
            const sessData = sessResp.ok ? await sessResp.json() : null;
            const state    = sessData ? sessData.state : null;

            connectSignalR();

            if (state === 'Active') {
                await loadOtherPlayers();
                if (sessData.roundContext && sessData.roundContext.round !== 'None') {
                    currentContext = sessData.roundContext;
                    setRole(deriveRole(sessData.roundContext), sessData.roundContext.round);
                    if (sessData.roundContext.round === 'Ingelijst') {
                        syncIngelijstTiles(sessData.roundContext.answerTiles);
                    }
                    onContextUpdated();
                }
                showView(gameView);
            } else {
                showView(waitView);
            }
        } catch (err) {
            console.error('Join error:', err);
            joinError.textContent = 'Verbindingsfout. Probeer opnieuw.';
        } finally {
            btnJoin.disabled = false;
        }
    }

    // ── Heartbeat ─────────────────────────────────────────────────────────────

    function startHeartbeat() {
        heartbeatInterval = setInterval(async () => {
            try {
                await fetch(`/api/sessions/${sessionId}/players/${playerId}/heartbeat`,
                    { method: 'POST' });
            } catch { /* ignore */ }
        }, HEARTBEAT_MS);
    }

    // ── Timer ─────────────────────────────────────────────────────────────────

    btnStart.addEventListener('click', toggleTimer);

    function toggleTimer() {
        if (gameEnded || btnStart.disabled || Date.now() < lockedUntil) return;
        if (timerRunning)                 stopTimer();
        else if (turnPhase !== 'stopped') {
            startTimer();
            if (inSlideshow() && currentContext.slide < 0) startSlides();
        }
    }

    // De Galerij: the candidate's Start also shows the first picture
    async function startSlides() {
        try {
            const resp = await fetch(`/api/sessions/${sessionId}/rounds/gallery/start${forTurn()}`, { method: 'POST' });
            if (!resp.ok) stopTimer();
        } catch (err) {
            console.error('gallery start failed:', err);
            stopTimer();
        }
    }

    btnResume.addEventListener('click', () => {
        if (gameEnded || btnStart.disabled || Date.now() < lockedUntil || timerRunning) return;
        startTimer();
    });

    // Whose turn was on screen: the server ignores a "Volgende speler" that is out of date
    function forTurn() {
        return `?candidateId=${currentContext.candidateId}&questionIndex=${currentContext.questionIndex}`;
    }

    function startTimer() {
        timerRunning = true;
        turnPhase = 'running';
        renderTurnButton();
        timerInterval = setInterval(tickTimer, 1000);
        if (hubConnection) hubConnection.invoke('BroadcastTimerStarted', sessionId, playerId).catch(() => {});
    }

    // Stopping the clock never ends the turn; the quizmaster's "Volgende speler" does
    function stopTimer() {
        if (!timerRunning) return;
        timerRunning = false;
        turnPhase = turnKey !== '' ? 'stopped' : 'ready';
        renderTurnButton();
        clearInterval(timerInterval);
        timerInterval = null;
        if (hubConnection) hubConnection.invoke('BroadcastTimerStopped', sessionId, playerId).catch(() => {});
    }

    function tickTimer() {
        if (score <= SCORE_MIN) { stopTimer(); return; }
        adjustScore(-1);
    }

    // ── Score ─────────────────────────────────────────────────────────────────

    btnMinus.addEventListener('click', () => { if (!gameEnded && !btnMinus.disabled) adjustScore(-scoreStep()); });
    btnPlus.addEventListener('click',  () => { if (!gameEnded && !btnPlus.disabled)  adjustScore(scoreStep()); });

    btnReset.addEventListener('click', () => {
        if (gameEnded || btnReset.disabled) return;
        stopTimer();
        setScore(SCORE_DEFAULT);
    });

    // A double tap on the quizmaster's check or cross counts once
    let judgeLockedUntil = 0;
    function judgeTap() {
        if (Date.now() < judgeLockedUntil) return false;
        judgeLockedUntil = Date.now() + TAP_LOCK_MS;
        return true;
    }

    btnPlayerCorrect.addEventListener('click', async () => {
        if (gameEnded || btnPlayerCorrect.disabled || !judgeTap()) return;
        if (inSlideshow()) {
            try {
                const resp = await fetch(
                    `/api/sessions/${sessionId}/rounds/marktile/${currentContext.slide}${forQuestion()}`, { method: 'POST' });
                if (resp.ok && hubConnection) hubConnection.invoke('BroadcastAnswerSound', sessionId, 'correct').catch(() => {});
            } catch (err) {
                console.error('marktile failed:', err);
            }
        } else if (currentRound === 'Round369') {
            // Quizmaster signals correct answer — REST handles tile + advance + sound
            btnPlayerCorrect.disabled = true;
            try {
                await fetch(`/api/sessions/${sessionId}/rounds/correct${forQuestion()}`, { method: 'POST' });
            } catch (err) {
                console.error('correct failed:', err);
            }
            refreshControls();
        } else if (currentRound === 'OpenDeur' || currentRound === 'Puzzel' || currentRound === 'Finale'
                || currentRound === 'CollectiefGeheugen') {
            // Quizmaster marks next correct answer tile sequentially
            if (!currentContext?.answerTiles) return;
            const nextTile = currentContext.answerTiles.findIndex(t => !t);
            if (nextTile === -1) return;  // all tiles already marked
            btnPlayerCorrect.disabled = true;
            try {
                const resp = await fetch(
                    `/api/sessions/${sessionId}/rounds/marktile/${nextTile}${forQuestion()}`, { method: 'POST' });
                if (resp.ok && hubConnection) hubConnection.invoke('BroadcastAnswerSound', sessionId, 'correct').catch(() => {});
                // Finale: the server applies the 20-point penalty to the opponent and moves
                // to the next question once the 5th answer is marked
            } catch (err) {
                console.error('marktile failed:', err);
            }
            refreshControls();
        } else {
            if (!hubConnection) return;
            hubConnection.invoke('BroadcastAnswerSound', sessionId, 'correct').catch(() => {});
        }
    });

    btnPlayerWrong.addEventListener('click', async () => {
        if (gameEnded || btnPlayerWrong.disabled || !judgeTap()) return;
        if (currentRound === 'Round369') {
            // Quizmaster signals wrong answer — REST handles turn advance + wrong sound
            btnPlayerWrong.disabled = true;
            try {
                await fetch(`/api/sessions/${sessionId}/rounds/nextturn${forTurn()}`, { method: 'POST' });
            } catch (err) {
                console.error('nextturn failed:', err);
            }
            refreshControls();
        } else {
            // Finale and other rounds: wrong sound only, no turn change
            if (!hubConnection) return;
            hubConnection.invoke('BroadcastAnswerSound', sessionId, 'wrong').catch(() => {});
        }
    });

    // ── Round controls ────────────────────────────────────────────────────────

    btnContinue.addEventListener('click', async () => {
        if (btnContinue.disabled || Date.now() < lockedUntil) return;
        btnContinue.disabled = true;
        try {
            await fetch(`/api/sessions/${sessionId}/rounds/continue`, { method: 'POST' });
        } catch (err) {
            console.error('continue failed:', err);
        }
        btnContinue.disabled = false;
    });

    // Quizmaster's "Volgende speler": passes the question on, also while the clock is running
    let volgendeLockedUntil = 0;
    btnVolgende.addEventListener('click', async () => {
        if (btnVolgende.disabled || Date.now() < volgendeLockedUntil) return;
        if (inSlideshow()) {
            // "Volgende": pass this picture. Shares the lock with "Goed", so one picture is judged once
            if (!judgeTap()) return;
            try {
                await fetch(`/api/sessions/${sessionId}/rounds/gallery/next?slide=${currentContext.slide}`
                    + `&questionIndex=${currentContext.questionIndex}`, { method: 'POST' });
            } catch (err) {
                console.error('gallery next failed:', err);
            }
            return;
        }
        btnVolgende.disabled = true;
        volgendeLockedUntil = Date.now() + TAP_LOCK_MS;
        try {
            await fetch(`/api/sessions/${sessionId}/rounds/nextturn${forTurn()}`, { method: 'POST' });
        } catch (err) {
            console.error('nextturn failed:', err);
            btnVolgende.disabled = false;
        }
    });

    // ── Score apply ───────────────────────────────────────────────────────────

    const clampScore = s => Math.min(SCORE_MAX, Math.max(SCORE_MIN, s));

    // Clock ticks and ±: send the difference, the server's score is leading (ScoreUpdated).
    async function adjustScore(delta) {
        score = clampScore(score + delta);    // shown at once
        updateOwnScore(score);
        try {
            const resp = await fetch(`/api/sessions/${sessionId}/players/${playerId}/score/adjust`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ delta })
            });
            if (resp.status === 409) {        // refused (Finale): back to the server's score
                score = (await resp.json()).score;
                updateOwnScore(score);
            }
        } catch (err) {
            console.error('Score push failed:', err);
        }
    }

    // Herstel: an absolute value
    async function setScore(newScore) {
        newScore = clampScore(newScore);
        if (newScore === score) return;
        score = newScore;
        updateOwnScore(score);
        try {
            await fetch(`/api/sessions/${sessionId}/players/${playerId}/score`, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ score })
            });
        } catch (err) {
            console.error('Score push failed:', err);
        }
    }

    function updateOwnScore(s) { ownScoreEl.textContent = s; }

    // ── Other players ─────────────────────────────────────────────────────────

    async function loadOtherPlayers() {
        try {
            const resp = await fetch(`/api/sessions/${sessionId}/players`);
            if (!resp.ok) return;
            const players = await resp.json();
            players
                .filter(p => p.playerId !== playerId)
                .forEach(p => upsertOtherTile(p.playerId, p.playerName, p.score, p.isStale));
        } catch { /* SignalR will keep it up to date */ }
    }

    function upsertOtherTile(pid, name, tileScore, isStale) {
        [othersSidebar, othersBottom].forEach(container => {
            const id = `${container.id}-${pid}`;
            let tile = document.getElementById(id);
            if (!tile) {
                tile = document.createElement('div');
                tile.className = 'others-tile';
                tile.id = id;
                tile.innerHTML = '<div class="others-score"></div><div class="others-name"></div>';
                container.appendChild(tile);
            }
            tile.querySelector('.others-score').textContent = tileScore;
            tile.querySelector('.others-name').textContent  = name;
            tile.classList.toggle('stale', !!isStale);
        });
    }

    function setOtherTileStale(pid, stale) {
        [othersSidebar, othersBottom].forEach(container => {
            const tile = document.getElementById(`${container.id}-${pid}`);
            if (tile) tile.classList.toggle('stale', stale);
        });
    }

    function updateOtherTileScore(pid, name, tileScore) {
        [othersSidebar, othersBottom].forEach(container => {
            const tile = document.getElementById(`${container.id}-${pid}`);
            if (tile) {
                tile.querySelector('.others-score').textContent = tileScore;
                tile.querySelector('.others-name').textContent  = name;
                tile.classList.remove('stale');
            } else {
                upsertOtherTile(pid, name, tileScore, false);
            }
        });
    }

    // ── Game ended ────────────────────────────────────────────────────────────

    function onGameEnded() {
        gameEnded = true;
        stopTimer();
        clearInterval(heartbeatInterval);
        clearIdentity();
        setRole(null, 'None');
        btnStart.disabled = true;
        btnReset.disabled = true;
        gameBanner.style.display = 'block';
        showView(gameView);
    }

    // A new round context from the server (event, or reload after a reconnect)
    function applyRound(ctx) {
        // The server moved on (turn, question or round): a running clock stops silently
        const prev = currentContext;
        if (timerRunning && (!prev || prev.round !== ctx.round
                || prev.candidateId !== ctx.candidateId
                || prev.questionIndex !== ctx.questionIndex
                || ctx.questionClosed)) {
            stopTimer();
        }
        currentContext = ctx;
        setRole(deriveRole(ctx), ctx.round);
        if (ctx.round === 'Ingelijst') {
            syncIngelijstTiles(ctx.answerTiles);
        }
        onContextUpdated();
    }

    // ── SignalR ──────────────────────────────────────────────────────────────

    function connectSignalR() {
        const connection = hubConnection = new signalR.HubConnectionBuilder()
            .withUrl('/gamehub')
            .withAutomaticReconnect()
            .build();

        connection.on('GameStarted', async () => {
            await loadOtherPlayers();
            showView(gameView);
        });

        connection.on('GameEnded', onGameEnded);
        // Sent when the scoreboard reveals the winner
        connection.on('WinnerAnnounced', name => {
            gameBanner.textContent = `Spel afgelopen. De slimste mens is ${name}!`;
        });

        connection.on('PlayerJoined', (pid, name, s) => {
            if (pid !== playerId) upsertOtherTile(pid, name, s, false);
        });

        connection.on('ScoreUpdated', (pid, name, s) => {
            if (pid === playerId) {
                score = s;
                updateOwnScore(s);
            } else {
                updateOtherTileScore(pid, name, s);
            }
        });

        connection.on('PlayerWentStale', pid => {
            if (pid !== playerId) setOtherTileStale(pid, true);
        });

        connection.on('PlayerReturned', pid => {
            if (pid !== playerId) setOtherTileStale(pid, false);
        });

        // ── Round events ─────────────────────────────────────────────────────

        connection.on('RoundChanged', applyRound);

        connection.on('TurnAdvanced', (candidateId, quizmasterId, questionIndex, quizmasterAttempt) => {
            if (!currentContext) return;
            currentContext.candidateId  = candidateId;
            currentContext.quizmasterId = quizmasterId;
            if (questionIndex !== undefined) currentContext.questionIndex = questionIndex;
            if (quizmasterAttempt !== undefined) currentContext.quizmasterAttempt = quizmasterAttempt;
            setRole(deriveRole(currentContext), currentContext.round);
            onContextUpdated();
        });

        connection.on('QuestionAdvanced', (questionIndex, questionText) => {
            if (!currentContext) return;
            currentContext.questionIndex = questionIndex;
            if (questionText !== undefined) currentContext.questionText = questionText;
            // Disable all controls when Round369 completes after question 15
            if (currentRound === 'Round369' && questionIndex > 15) {
                setRole(null, 'None');
            }
            onContextUpdated();
        });

        connection.on('TileMarked', (tileIndex, _round, revealed) => {
            if (currentContext?.answerTiles) currentContext.answerTiles[tileIndex] = true;
            if (currentContext && revealed) {
                if (!Array.isArray(currentContext.revealedAnswers)) currentContext.revealedAnswers = [];
                currentContext.revealedAnswers[tileIndex] = revealed;
            }
            onContextUpdated();
            const btn = document.querySelector(`.ingelijst-tile[data-tile="${tileIndex}"]`);
            if (btn) { btn.classList.add('correct'); btn.disabled = true; }
        });

        keepConnected(connection, sessionId, resync);
    }

    async function resync() {
        if (gameEnded || !playerId) return;
        const resp = await fetch(`/api/sessions/${sessionId}`);
        if (resp.status === 404) { onGameEnded(); return; }   // ended while we were away
        if (!resp.ok) return;
        const data = await resp.json();
        const me = data.players.find(p => p.playerId === playerId);
        if (!me) return;
        score = me.score;
        updateOwnScore(score);
        data.players
            .filter(p => p.playerId !== playerId)
            .forEach(p => upsertOtherTile(p.playerId, p.playerName, p.score, p.isStale));
        if (data.state !== 'Active') return;
        if (data.roundContext && data.roundContext.round !== 'None') applyRound(data.roundContext);
        showView(gameView);
    }

    // ── Resume ───────────────────────────────────────────────────────────────

    async function tryResume(pid, name) {
        try {
            const hbResp = await fetch(
                `/api/sessions/${sessionId}/players/${pid}/heartbeat`,
                { method: 'POST' });

            if (hbResp.status === 404) {
                clearIdentity();
                showView(joinView);
                nameInput.focus();
                return;
            }

            const sessResp = await fetch(`/api/sessions/${sessionId}`);
            if (!sessResp.ok) {
                clearIdentity();
                showView(joinView);
                nameInput.focus();
                return;
            }
            const sessData = await sessResp.json();
            const me = sessData.players.find(p => p.playerId === pid);

            playerId = pid;
            score    = me ? me.score : SCORE_DEFAULT;
            ownNameEl.textContent = name;
            updateOwnScore(score);
            startHeartbeat();
            connectSignalR();

            sessData.players
                .filter(p => p.playerId !== pid)
                .forEach(p => upsertOtherTile(p.playerId, p.playerName, p.score, p.isStale));

            if (sessData.state === 'Ended') {
                showView(gameView);
                onGameEnded();
            } else if (sessData.state === 'Active') {
                if (sessData.roundContext && sessData.roundContext.round !== 'None') {
                    currentContext = sessData.roundContext;
                    setRole(deriveRole(sessData.roundContext), sessData.roundContext.round);
                    if (sessData.roundContext.round === 'Ingelijst') {
                        syncIngelijstTiles(sessData.roundContext.answerTiles);
                    }
                    onContextUpdated();
                }
                showView(gameView);
            } else {
                showView(waitView);
            }
        } catch (err) {
            console.error('Resume failed:', err);
            clearIdentity();
            showView(joinView);
            nameInput.focus();
        }
    }

    // ── Initialise ───────────────────────────────────────────────────────────

    document.getElementById('joinSessionCode').textContent = `Sessie ${sessionId}`;

    const saved = loadIdentity();
    if (saved) {
        tryResume(saved.playerId, saved.playerName);
    } else {
        showView(joinView);
        nameInput.focus();
    }

}());
