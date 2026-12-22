const query = new URLSearchParams(location.search);
const projectId = query.get('v') ?? query.get('id');
const media = document.querySelector('hlsjs-video');

const send = (details) => {
    const report = JSON.stringify({ projectId, ...details });
    navigator.sendBeacon('/api/playback-errors', new Blob([report], { type: 'application/json' }));
};

media?.addEventListener('error', () => send({ code: media.error?.code ?? 0 }), { once: true });
media?.addEventListener('playing', () => send({ code: 0, started: true }), { once: true });
