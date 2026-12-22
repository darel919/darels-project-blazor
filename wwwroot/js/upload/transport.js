import { api } from './api.js';
import { session } from './session.js';
import { showJobError } from './view.js';

const FIRST_POLL_MS = 1000;
const POLL_INTERVAL_MS = 2000;
const MAX_POLL_DELAY_MS = 15000;

export function stopWatching() {
    session.watching = false;
    session.stream?.close();
    session.stream = null;
    clearTimeout(session.pollTimer);
    session.pollTimer = null;
}

export function openStream(jobId, applyJob) {
    const stream = new EventSource('/api/jobs/events');
    session.stream = stream;
    stream.addEventListener('message', (event) => {
        const job = JSON.parse(event.data);
        if (job.id === jobId && session.jobId === jobId) {
            applyJob(job);
        }
    });
    stream.addEventListener('error', () => {
        stream.close();
        if (session.stream === stream) {
            session.stream = null;
        }
        if (session.watching && session.jobId === jobId) {
            startPolling(jobId, applyJob);
        }
    });
}

export function startPolling(jobId, applyJob) {
    schedulePoll(jobId, applyJob, FIRST_POLL_MS);
}

export async function refreshJob(jobId, applyJob) {
    const job = await api(`/api/jobs/${encodeURIComponent(jobId)}`);
    if (session.watching && session.jobId === jobId) {
        applyJob(job);
    }
}

function schedulePoll(jobId, applyJob, delay) {
    clearTimeout(session.pollTimer);
    session.pollTimer = setTimeout(() => pollOnce(jobId, applyJob, delay), delay);
}

async function pollOnce(jobId, applyJob, delay) {
    session.pollTimer = null;
    let next = POLL_INTERVAL_MS;
    try {
        await refreshJob(jobId, applyJob);
    } catch (error) {
        showJobError(error.message);
        next = Math.min(delay * 2, MAX_POLL_DELAY_MS);
    }
    if (session.watching && session.jobId === jobId) {
        schedulePoll(jobId, applyJob, next);
    }
}
