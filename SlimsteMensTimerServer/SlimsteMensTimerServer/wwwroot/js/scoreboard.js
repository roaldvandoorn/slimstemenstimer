/* scoreboard.js — manages the real-time scoreboard page */

(function () {
    'use strict';

    // ── State ────────────────────────────────────────────────────────────────

    const params    = new URLSearchParams(window.location.search);
    const sessionId = params.get('session');

    let currentContext = null;  // last received RoundContext
    let isHost         = false; // score correction only works on the host machine

    // ── DOM refs ─────────────────────────────────────────────────────────────

    const grid           = document.getElementById('scoreGrid');
    const banner         = document.getElementById('banner');
    const sessionEl      = document.getElementById('sessionSubtitle');
    const btnEnd         = document.getElementById('btnEndGame');
    const btnNew         = document.getElementById('btnNewGame');
    const btnMute        = document.getElementById('btnMute');
    const roundHeaderEl  = document.getElementById('roundHeader');
    const roundNameEl    = document.getElementById('roundName');
    const roundTilesEl   = document.getElementById('roundTiles');
    const roundPointsEl  = document.getElementById('roundPoints');
    const roundControlsEl = document.getElementById('roundControls');
    const questionAreaEl  = document.getElementById('questionArea');
    const questionTextEl  = document.getElementById('boardQuestionText');
    const conceptGridEl   = document.getElementById('boardConceptGrid');
    const closedAnswerEl  = document.getElementById('boardClosedAnswer');
    const galleryEl       = document.getElementById('galleryArea');

    // ── Sound engine ─────────────────────────────────────────────────────────

    const sounds = {
        gameStart: new Audio('/audio/game-start.mp3'),
        clock:     new Audio('/audio/clock-tick.mp3'),
        scoreZero: new Audio('/audio/score-zero.mp3'),
        correct:   new Audio('/audio/correct.mp3'),
        wrong:     new Audio('/audio/wrong.mp3'),
    };
    sounds.clock.loop = true;

    let muted        = false;
    let activeTimers = new Set();

    function playSound(sound) {
        if (muted) return;
        sound.currentTime = 0;
        sound.play().catch(() => {});
    }

    function updateClockLoop() {
        if (activeTimers.size > 0) {
            if (sounds.clock.paused) playSound(sounds.clock);
        } else {
            sounds.clock.pause();
            sounds.clock.currentTime = 0;
        }
    }

    // ── Guard ────────────────────────────────────────────────────────────────

    if (!sessionId) {
        banner.textContent = 'Geen sessie opgegeven.';
        banner.style.display = 'block';
        btnEnd.style.display = 'none';
    } else {
        sessionEl.textContent = `Sessie: ${sessionId}`;
        init();
    }

    // ── Host controls ────────────────────────────────────────────────────────

    btnEnd.addEventListener('click', async () => {
        btnEnd.disabled = true;
        try {
            const resp = await fetch(`/api/sessions/${sessionId}`, { method: 'DELETE' });
            if (resp.ok) {
                showGameEnded();
            } else {
                btnEnd.disabled = false;
            }
        } catch (err) {
            console.error('Failed to end session:', err);
            btnEnd.disabled = false;
        }
    });

    btnNew.addEventListener('click', () => {
        window.location.href = '/lobby.html';
    });

    // ── Mute toggle ───────────────────────────────────────────────────────────

    btnMute.addEventListener('click', () => {
        muted = !muted;
        if (muted) {
            sounds.clock.pause();
            btnMute.textContent = '🔇';
            btnMute.title = 'Geluid uit';
            btnMute.classList.add('muted');
        } else {
            updateClockLoop();
            btnMute.textContent = '🔊';
            btnMute.title = 'Geluid aan';
            btnMute.classList.remove('muted');
        }
    });

    let gameOver = false;

    function showGameEnded() {
        gameOver = true;
        banner.innerHTML = 'Het spel is afgelopen. <a href="/lobby.html" class="banner-link">Nieuw Spel</a>';
        banner.style.display = 'block';
        btnEnd.style.display = 'none';
        btnNew.style.display = 'inline-block';
        roundControlsEl.style.display = 'none';
        // After the last question the remaining answers stay on the end screen
        if (currentContext?.questionClosed) return;
        roundHeaderEl.style.display = 'none';
        roundTilesEl.style.display  = 'none';
        questionAreaEl.style.display  = 'none';
        galleryEl.style.display       = 'none';
    }

    // ── Winner screen (#35) ──────────────────────────────────────────────────

    const winnerScreen = document.getElementById('winnerScreen');
    const btnWinnerBack = document.getElementById('btnWinnerBack');
    let hubConnection = null;
    let winnerHandled = false;

    // Only a finished game has a winner: the Finale with a finalist at 0 (not "Beëindig spel")
    function ranking() {
        if (currentContext?.round !== 'Finale') return null;
        const players = [...document.querySelectorAll('.player-tile')].map(tile => {
            const id = tile.id.replace('tile-', '');
            const score = Number(tile.querySelector('.score').textContent);
            return {
                name:     tile.querySelector('.name').textContent,
                score,
                // The list shows a finalist's points from before the Finale, not what is left
                listed:   currentContext.finalistStartScores?.[id] ?? score,
                finalist: currentContext.finalistIds.includes(id),
            };
        });
        const finalists = players.filter(p => p.finalist);
        if (!finalists.some(p => p.score === 0) || !finalists.some(p => p.score > 0)) return null;
        // Winner, the other finalist, then everybody else by score
        return players.sort((a, b) => (b.finalist - a.finalist) || (b.score - a.score));
    }

    // With the last answers on screen the host chooses the moment; without them it follows by itself
    function prepareWinner() {
        const players = ranking();
        if (!players || winnerHandled) return;
        winnerHandled = true;

        if (!currentContext.questionClosed) {
            btnWinnerBack.textContent = 'Terug naar het scorebord';
            setTimeout(() => showWinner(players), 3000);
        }
        const btn = document.createElement('button');
        btn.className   = 'btn btn-volgende';
        btn.textContent = 'Toon de winnaar';
        btn.disabled    = true;
        setTimeout(() => { btn.disabled = false; }, 700);
        btn.addEventListener('click', () => showWinner(players));
        roundControlsEl.innerHTML = '';
        roundControlsEl.appendChild(btn);
        roundControlsEl.style.display = 'flex';
    }

    let announced = false;
    function showWinner(players) {
        document.getElementById('winnerName').textContent = players[0].name;
        const list = document.getElementById('winnerRanking');
        list.innerHTML = '';
        players.forEach(p => {
            const li = document.createElement('li');
            const name = document.createElement('span');
            const score = document.createElement('span');
            name.textContent  = p.name;
            score.textContent = p.listed;
            li.append(name, score);
            list.appendChild(li);
        });
        winnerScreen.hidden = false;

        if (announced) return;
        announced = true;
        hubConnection?.invoke('AnnounceWinner', sessionId, players[0].name).catch(() => {});
    }

    btnWinnerBack.addEventListener('click', () => { winnerScreen.hidden = true; });
    document.getElementById('btnWinnerNew').addEventListener('click', () => btnNew.click());

    // ── Init ─────────────────────────────────────────────────────────────────

    async function init() {
        await loadHostFlag();
        await loadSession();
        connectSignalR();
        playSound(sounds.gameStart);
    }

    async function loadSession() {
        try {
            const resp = await fetch(`/api/sessions/${sessionId}`);
            if (!resp.ok) return;
            const data = await resp.json();

            // Render player tiles
            if (Array.isArray(data.players)) {
                // Tiles in seating order (the lobby's order); latecomers at the end
                const seat = p => {
                    const i = (data.playerOrder || []).indexOf(p.playerId);
                    return i < 0 ? Number.MAX_SAFE_INTEGER : i;
                };
                [...data.players].sort((a, b) => seat(a) - seat(b))
                    .forEach(p => upsertTile(p.playerId, p.playerName, p.score, p.isStale));
            }

            // Restore round state if game is already in progress
            if (data.roundContext && data.roundContext.round !== 'None') {
                renderRound(data.roundContext);
            }
        } catch (err) {
            console.error('Failed to load session:', err);
        }
    }

    // ── Score correction (host only) ─────────────────────────────────────────

    const scoreDialog = document.getElementById('scoreDialog');
    const scoreForm   = document.getElementById('scoreForm');
    const scoreInput  = document.getElementById('scoreInput');
    const scoreError  = document.getElementById('scoreDialogError');
    let correcting    = null;   // playerId in the dialog

    async function loadHostFlag() {
        try {
            const resp = await fetch('/api/questions/status');
            if (resp.ok) isHost = !!(await resp.json()).isLocal;
        } catch { /* no correction on this device */ }
    }

    grid.addEventListener('click', e => {
        const tile = e.target.closest('.player-tile');
        if (!isHost || !tile) return;
        correcting = tile.id.replace('tile-', '');
        document.getElementById('scoreDialogTitle').textContent =
            `Score van ${tile.querySelector('.name').textContent}`;
        scoreInput.value = tile.querySelector('.score').textContent;
        scoreError.textContent = '';
        scoreDialog.showModal();
        scoreInput.select();
    });

    document.getElementById('scoreCancel').addEventListener('click', () => scoreDialog.close());

    scoreForm.addEventListener('submit', async e => {
        e.preventDefault();
        const score = Number(scoreInput.value);

        // 0 for a finalist ends the game, which cannot be undone
        if (score === 0 && currentContext?.round === 'Finale'
                && currentContext.finalistIds.includes(correcting)
                && !window.confirm('Met 0 punten is het spel afgelopen. Doorgaan?')) return;

        try {
            const resp = await fetch(`/api/sessions/${sessionId}/players/${correcting}/score/correct`, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ score })
            });
            if (resp.ok) scoreDialog.close();
            else scoreError.textContent = `Opslaan mislukt (${resp.status}).`;
        } catch (err) {
            console.error('score correction failed:', err);
            scoreError.textContent = 'Verbindingsfout.';
        }
    });

    // ── Score tile management ─────────────────────────────────────────────────

    function tileId(playerId) { return `tile-${playerId}`; }

    function upsertTile(playerId, playerName, score, isStale) {
        let tile = document.getElementById(tileId(playerId));
        if (!tile) {
            tile = document.createElement('div');
            tile.className = 'player-tile';
            tile.id = tileId(playerId);
            tile.innerHTML = `<div class="score">0</div><div class="name"></div>`;
            if (isHost) {
                tile.classList.add('correctable');
                tile.title = 'Tik om de score te corrigeren';
            }
            grid.appendChild(tile);
        }
        tile.querySelector('.score').textContent = score;
        tile.querySelector('.name').textContent  = playerName;
        tile.classList.toggle('stale', !!isStale);

        // Re-apply role highlights if a round is active
        if (currentContext) highlightRoles(currentContext);
    }

    function setTileStale(playerId, stale) {
        const tile = document.getElementById(tileId(playerId));
        if (tile) tile.classList.toggle('stale', stale);
    }

    // ── Round rendering ───────────────────────────────────────────────────────

    const ROUND_LABELS = {
        Round369:  '3-6-9',
        OpenDeur:  'Open Deur',
        Puzzel:    'Puzzel',
        Ingelijst: 'Ingelijst',
        Galerij:   'De Galerij',
        CollectiefGeheugen: 'Collectief Geheugen',
        Finale:    'Finale',
    };
    const SCORING_QUESTIONS = new Set([3, 6, 9, 12, 15]);
    const QUESTION_ROUNDS = ['OpenDeur', 'Puzzel', 'Ingelijst', 'Galerij', 'CollectiefGeheugen'];

    // Collectief Geheugen: the story leaves the screen at the first Start and returns in the review step
    let hiddenStory = '';
    const storyKey = ctx => `${ctx.round}:${ctx.questionIndex}`;

    function renderRound(ctx) {
        currentContext = ctx;

        // Round header
        const label = ROUND_LABELS[ctx.round] || '';
        if (label) {
            const playerCount = document.querySelectorAll('.player-tile').length;
            let suffix = '';
            if (ctx.round === 'Round369') {
                suffix = ` — Vraag ${Math.min(ctx.questionIndex, 15)} / 15`
                       + (ctx.quizmasterAttempt ? ' — laatste kans voor de quizmaster' : '');
            } else if (QUESTION_ROUNDS.includes(ctx.round)) {
                suffix = ctx.roundComplete
                    ? ' — afgelopen'
                    : ` — Vraag ${ctx.questionIndex} van ${playerCount}`;
            }
            roundNameEl.textContent = label + suffix;
            roundPointsEl.textContent = scoringText(ctx);
            roundHeaderEl.style.display = 'block';
        } else {
            roundHeaderEl.style.display = 'none';
        }

        // Score tile visibility (Finale hides non-finalists)
        document.querySelectorAll('.player-tile').forEach(tile => {
            const pid = tile.id.replace('tile-', '');
            if (ctx.round === 'Finale') {
                tile.style.display = ctx.finalistIds.includes(pid) ? '' : 'none';
            } else {
                tile.style.display = '';
            }
        });

        // Role highlights
        highlightRoles(ctx);

        // Round-specific tile area
        renderRoundTiles(ctx);
    }

    // What a correct answer is worth (scoreboard only, the phones stay uncluttered)
    function scoringText(ctx) {
        const p = ctx.pointsPerAnswer;
        switch (ctx.round) {
            case 'Round369':
                if (ctx.questionIndex > 15) return '';
                return SCORING_QUESTIONS.has(ctx.questionIndex)
                    ? `+${p} punten voor een goed antwoord` : 'Geen punten bij deze vraag';
            case 'OpenDeur':
            case 'Galerij':
            case 'Ingelijst': return ctx.roundComplete ? '' : `+${p} per goed antwoord`;
            case 'Puzzel':    return ctx.roundComplete ? '' : `+${p} per trefwoord`;
            case 'CollectiefGeheugen':
                return ctx.roundComplete || ctx.questionClosed ? '' : `+${p} voor het volgende goede antwoord`;
            case 'Finale':    return `\u2212${p} voor de tegenstander per goed antwoord`;
            default:          return '';
        }
    }

    function highlightRoles(ctx) {
        document.querySelectorAll('.player-tile').forEach(tile => {
            const pid = tile.id.replace('tile-', '');
            tile.classList.remove('candidate-highlight', 'quizmaster-highlight');
            if (pid === ctx.candidateId)   tile.classList.add('candidate-highlight');
            else if (pid === ctx.quizmasterId) tile.classList.add('quizmaster-highlight');
        });
    }

    // The server knows which selected round comes next (#34)
    function addNextRoundButton(ctx) {
        if (ctx.nextRound) {
            addStartRoundButton(ctx.nextRound.toLowerCase(), `Start ${ROUND_LABELS[ctx.nextRound]}`);
        }
    }

    function addStartRoundButton(roundName, label) {
        const btn = document.createElement('button');
        btn.className   = 'btn btn-start-round';
        btn.textContent = label;
        btn.addEventListener('click', async () => {
            btn.disabled = true;
            try {
                await fetch(`/api/sessions/${sessionId}/rounds/start/${roundName}`, { method: 'POST' });
            } catch (err) {
                console.error(`start/${roundName} failed:`, err);
                btn.disabled = false;
            }
        });
        roundControlsEl.appendChild(btn);
        roundControlsEl.style.display = 'flex';
    }

    // Internal question mode: question text (+ Puzzel concepts); hidden for physical cards
    function renderQuestionArea(ctx) {
        const show = ctx.questionMode === 'Internal' && !!ctx.questionText
                  && (!ctx.roundComplete || ctx.questionClosed);
        questionAreaEl.style.display = show ? 'block' : 'none';
        if (!show) return;
        // "Puzzel 12" is only a number; say what to do instead
        questionTextEl.textContent = ctx.round === 'Puzzel' && /^Puzzel \d+$/.test(ctx.questionText)
            ? 'Zoek de drie verbanden' : ctx.questionText;
        // De Galerij sends its text (the theme) only in the review step
        if (ctx.round === 'Galerij') questionTextEl.textContent = `Verband: ${ctx.questionText}`;
        const isStory = ctx.round === 'CollectiefGeheugen';
        questionTextEl.classList.toggle('story', isStory);
        // After the first Start only the closing question stays ("Wat weet je van …?")
        if (isStory && !ctx.questionClosed && hiddenStory === storyKey(ctx)) {
            const at = ctx.questionText.lastIndexOf('Wat weet je van ');
            if (at >= 0) questionTextEl.textContent = ctx.questionText.slice(at);
        }
        // 3-6-9 has no answer tiles: its single answer is shown under the question
        closedAnswerEl.textContent = ctx.round === 'Round369' && ctx.closedAnswers
            ? `Antwoord: ${ctx.closedAnswers[0]}` : '';
        const concepts = Array.isArray(ctx.concepts) ? ctx.concepts : [];
        conceptGridEl.style.display = concepts.length ? 'grid' : 'none';
        conceptGridEl.innerHTML = '';
        concepts.forEach((c, i) => {
            const cell = document.createElement('div');
            const g = ctx.conceptGroups ? ctx.conceptGroups[i] : -1;
            cell.className = 'concept' + (g >= 0 ? ` group-${g}` : '');
            cell.textContent = c;
            conceptGridEl.appendChild(cell);
        });
    }

    // De Galerij: the slideshow one picture at a time; afterwards the missed pictures are gone
    // until the review step shows all eight with their answers
    const preloaded = new Set();
    function renderGallery(ctx) {
        galleryEl.innerHTML = '';
        galleryEl.style.display = 'none';
        if (ctx.round !== 'Galerij' || (ctx.roundComplete && !ctx.questionClosed)) return;
        const pictures = ctx.pictures || [];
        pictures.filter(url => !preloaded.has(url)).forEach(url => { preloaded.add(url); new Image().src = url; });

        const caption = text => {
            const el = document.createElement('div');
            el.className = 'gallery-caption';
            el.textContent = text;
            return el;
        };
        const picture = (url, alt) => {
            const img = document.createElement('img');
            img.src = url;
            img.alt = alt;
            return img;
        };

        galleryEl.classList.toggle('overview', !!ctx.closedAnswers);
        if (ctx.closedAnswers) {
            pictures.forEach((url, i) => {
                const cell = document.createElement('figure');
                cell.className = ctx.answerTiles[i] ? 'found' : 'missed';
                cell.append(picture(url, ''), caption(ctx.closedAnswers[i]));
                galleryEl.appendChild(cell);
            });
        } else if (ctx.slide < 0) {
            galleryEl.appendChild(caption('De kandidaat drukt op Start'));
        } else if (ctx.slide < pictures.length) {
            galleryEl.append(picture(pictures[ctx.slide], `Plaatje ${ctx.slide + 1}`),
                             caption(`Plaatje ${ctx.slide + 1} van ${pictures.length}`));
        } else {
            return;
        }
        galleryEl.style.display = ctx.closedAnswers ? 'grid' : 'block';
    }

    // A tile shows its number; once marked correct (internal mode) the answer text
    function fillTile(box, i, ctx) {
        const answer = Array.isArray(ctx.revealedAnswers) ? ctx.revealedAnswers[i] : null;
        if (answer && ctx.answerTiles[i]) {
            box.classList.add('revealed');
            box.textContent = `${i + 1}. ${answer}`;
        } else if (ctx.closedAnswers) {
            box.classList.add('revealed', 'missed');   // review step: not found
            box.textContent = `${i + 1}. ${ctx.closedAnswers[i]}`;
        } else {
            box.textContent = i + 1;
        }
    }

    function renderRoundTiles(ctx) {
        updateSkip();
        renderQuestionArea(ctx);
        renderGallery(ctx);
        roundTilesEl.innerHTML   = '';
        roundControlsEl.innerHTML = '';
        roundTilesEl.style.display   = 'none';
        roundControlsEl.style.display = 'none';

        switch (ctx.round) {
            case 'Round369':  renderRound369Tiles(ctx);              break;
            case 'OpenDeur':
                renderAnswerTiles(ctx, 4);
                addVolgendeButton(ctx);
                addNextRoundButton(ctx);
                break;
            case 'Puzzel':
                renderAnswerTiles(ctx, 3);
                addVolgendeButton(ctx);
                addNextRoundButton(ctx);
                break;
            case 'Ingelijst':
                renderIngelijstTiles(ctx);
                addVolgendeButton(ctx);
                addNextRoundButton(ctx);
                break;
            case 'Galerij':
                // The review step shows the answers under the pictures
                if (!ctx.closedAnswers && !ctx.roundComplete) renderAnswerTiles(ctx, 8);
                if (ctx.slide >= 8) addVolgendeButton(ctx);
                addNextRoundButton(ctx);
                break;
            case 'CollectiefGeheugen':
                renderAnswerTiles(ctx, 5);
                addVolgendeButton(ctx);
                addNextRoundButton(ctx);
                break;
            case 'Finale':
                renderAnswerTiles(ctx, 5);
                addVolgendeButton(ctx);
                break;
        }

        // Review step: the only control is "Volgende vraag / Volgende ronde"
        if (ctx.questionClosed) {
            roundControlsEl.innerHTML = '';
            addContinueButton(ctx);
        }
    }

    function addContinueButton(ctx) {
        const btn = document.createElement('button');
        btn.className   = 'btn btn-volgende';
        btn.textContent = ctx.lastOfRound ? 'Volgende ronde' : 'Volgende vraag';
        btn.disabled    = true;
        setTimeout(() => { btn.disabled = false; }, 700);   // no double tap from "Volgende"
        btn.addEventListener('click', async () => {
            btn.disabled = true;
            try {
                await fetch(`/api/sessions/${sessionId}/rounds/continue`, { method: 'POST' });
            } catch (err) {
                console.error('continue failed:', err);
                btn.disabled = false;
            }
        });
        roundControlsEl.appendChild(btn);
        roundControlsEl.style.display = 'flex';
    }

    function renderRound369Tiles(ctx) {
        roundTilesEl.className   = 'round-tiles round-tiles-369';
        roundTilesEl.style.display = 'flex';
        for (let i = 1; i <= 15; i++) {
            const box = document.createElement('div');
            box.className = 'round-tile';
            if (SCORING_QUESTIONS.has(i))  box.classList.add('scoring');
            if (i === ctx.questionIndex)   box.classList.add('current');
            if (ctx.answerTiles[i - 1])    box.classList.add('correct');
            box.textContent = i;
            roundTilesEl.appendChild(box);
        }

        // After all 15 questions, offer transition to next round
        if (ctx.questionIndex > 15) {
            addNextRoundButton(ctx);
        }
    }

    function renderAnswerTiles(ctx, count) {
        roundTilesEl.className   = 'round-tiles' + (ctx.questionMode === 'Internal' ? ' answer-row' : '');
        roundTilesEl.style.display = 'flex';
        for (let i = 0; i < count; i++) {
            const box = document.createElement('div');
            box.className = 'round-tile' + (ctx.answerTiles[i] ? ' correct' : '');
            fillTile(box, i, ctx);
            roundTilesEl.appendChild(box);
        }
    }

    function renderIngelijstTiles(ctx) {
        roundTilesEl.className   = 'round-tiles tile-grid-2x5' + (ctx.questionMode === 'Internal' ? ' internal' : '');
        roundTilesEl.style.display = 'grid';
        for (let i = 0; i < 10; i++) {
            const box = document.createElement('div');
            box.className = 'round-tile' + (ctx.answerTiles[i] ? ' correct' : '');
            fillTile(box, i, ctx);
            roundTilesEl.appendChild(box);
        }
    }

    // Vraag overslaan (#39): only the scoreboard, until somebody plays on the question. The server
    // decides; the 3-6-9 events carry no full context, so it is asked after every change.
    const skipBtn = document.getElementById('skipBtn');
    let skipDraw = null;
    let skipRequest = 0;

    async function updateSkip() {
        const request = ++skipRequest;
        try {
            const resp = await fetch(`/api/sessions/${sessionId}`);
            const round = resp.ok ? (await resp.json()).roundContext : null;
            if (request !== skipRequest) return;
            skipDraw = round && round.canSkip ? round.draw : null;
        } catch {
            skipDraw = null;
        }
        skipBtn.style.display = skipDraw === null ? 'none' : '';
    }

    skipBtn.addEventListener('click', async () => {
        const draw = skipDraw;
        if (draw === null) return;
        if (!confirm('Deze vraag overslaan? De vraag wordt uitgeschakeld en er komt een andere.')) return;
        skipBtn.disabled = true;
        try {
            await fetch(`/api/sessions/${sessionId}/rounds/skip?draw=${draw}`, { method: 'POST' });
        } catch (err) {
            console.error('skip failed:', err);
        }
        skipBtn.disabled = false;
        updateSkip();
    });

    // Volgende speler: passes the question to the next candidate (question rounds and Finale)
    let volgendeLockedUntil = 0;
    function addVolgendeButton(ctx) {
        if (ctx.roundComplete) return;
        const btn = document.createElement('button');
        btn.className   = 'btn btn-volgende';
        btn.textContent = 'Volgende speler';
        btn.addEventListener('click', async () => {
            if (Date.now() < volgendeLockedUntil) return;
            volgendeLockedUntil = Date.now() + 700;
            btn.disabled = true;
            try {
                await fetch(`/api/sessions/${sessionId}/rounds/nextturn`
                    + `?candidateId=${ctx.candidateId}&questionIndex=${ctx.questionIndex}`, { method: 'POST' });
            } catch (err) {
                console.error('nextturn failed:', err);
            }
            btn.disabled = false;
        });
        roundControlsEl.appendChild(btn);
        roundControlsEl.style.display = 'flex';
    }

    // ── SignalR ──────────────────────────────────────────────────────────────

    function connectSignalR() {
        const connection = hubConnection = new signalR.HubConnectionBuilder()
            .withUrl('/gamehub')
            .withAutomaticReconnect()
            .build();

        connection.on('PlayerJoined', (playerId, playerName, score) => {
            upsertTile(playerId, playerName, score, false);
        });

        connection.on('ScoreUpdated', (playerId, playerName, score) => {
            upsertTile(playerId, playerName, score, false);
            if (score === 0) {
                activeTimers.delete(playerId);
                updateClockLoop();
                playSound(sounds.scoreZero);
            }
        });

        connection.on('PlayerWentStale', playerId => setTileStale(playerId, true));
        connection.on('PlayerReturned',  playerId => setTileStale(playerId, false));

        connection.on('GameEnded', () => {
            skipRequest++;
            skipBtn.style.display = 'none';
            activeTimers.clear();
            updateClockLoop();
            showGameEnded();
            prepareWinner();
        });

        connection.on('AnswerSound', soundType => {
            if (soundType === 'correct') playSound(sounds.correct);
            else if (soundType === 'wrong') playSound(sounds.wrong);
        });

        connection.on('TimerStarted', playerId => {
            activeTimers.add(playerId);
            updateClockLoop();
            updateSkip();
            if (currentContext && currentContext.round === 'CollectiefGeheugen') {
                hiddenStory = storyKey(currentContext);
                renderQuestionArea(currentContext);
            }
        });

        connection.on('TimerStopped', playerId => {
            activeTimers.delete(playerId);
            updateClockLoop();
        });

        // ── Round events ─────────────────────────────────────────────────────

        connection.on('RoundChanged', ctx => {
            renderRound(ctx);
        });

        connection.on('TileMarked', (tileIndex, _round, revealed) => {
            if (!currentContext) return;
            currentContext.answerTiles[tileIndex] = true;
            if (revealed) {
                if (!Array.isArray(currentContext.revealedAnswers)) currentContext.revealedAnswers = [];
                currentContext.revealedAnswers[tileIndex] = revealed;
            }
            renderRoundTiles(currentContext);
        });

        connection.on('QuestionAdvanced', (questionIndex, questionText) => {
            if (!currentContext) return;
            currentContext.questionIndex = questionIndex;
            if (questionText !== undefined) currentContext.questionText = questionText;
            renderRound(currentContext);
        });

        connection.on('TurnAdvanced', (candidateId, quizmasterId, questionIndex, quizmasterAttempt) => {
            if (!currentContext) return;
            currentContext.candidateId   = candidateId;
            currentContext.quizmasterId  = quizmasterId;
            if (questionIndex !== undefined) currentContext.questionIndex = questionIndex;
            if (quizmasterAttempt !== undefined) currentContext.quizmasterAttempt = quizmasterAttempt;
            renderRound(currentContext);
        });

        // A missed "TimerStopped" would leave the clock ticking for ever
        connection.onreconnecting(() => { activeTimers.clear(); updateClockLoop(); });

        keepConnected(connection, sessionId, resync);
    }

    // The session is deleted when the game ends, so "not found" means it ended meanwhile
    async function resync() {
        if (gameOver) return;
        const resp = await fetch(`/api/sessions/${sessionId}`);
        if (resp.status === 404) showGameEnded();
        else await loadSession();
    }

}());
