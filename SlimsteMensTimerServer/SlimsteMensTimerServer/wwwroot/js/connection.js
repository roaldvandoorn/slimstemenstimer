/* connection.js — keeps a page's SignalR connection alive (scoreboard, lobby, phone) */

// Events sent while a page was disconnected or asleep are lost, so after every (re)connect and
// when the page becomes visible again it joins its group and reloads the state (`resync`).
function keepConnected(connection, sessionId, resync) {
    'use strict';
    const RETRY_MS = 5000;
    let starting = false;

    async function sync() {
        try {
            await connection.invoke('JoinSessionGroup', sessionId);
        } catch (err) {
            console.error('SignalR join error:', err);   // e.g. the session is gone: resync shows it
        }
        try {
            await resync();
        } catch (err) {
            console.error('Reload after connect failed:', err);
        }
    }

    async function start() {
        if (starting || connection.state !== 'Disconnected') return;
        starting = true;
        try {
            await connection.start();
            await sync();
        } catch (err) {
            console.error('SignalR connect error:', err);
            setTimeout(start, RETRY_MS);
        } finally {
            starting = false;
        }
    }

    connection.onreconnected(sync);
    connection.onclose(() => setTimeout(start, RETRY_MS));
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState !== 'visible') return;
        if (connection.state === 'Disconnected') start();
        else if (connection.state === 'Connected') sync();
    });
    start();
}
