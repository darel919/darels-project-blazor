import { dom } from './dom.js';
import { el } from './elements.js';
import { formatBytes, formatDuration } from './format.js';

export const TERMINAL = new Set(['ready', 'failed', 'canceled']);
const CANCELABLE = new Set(['uploading', 'uploaded', 'probing', 'awaitingOptions', 'queued', 'processing', 'validating']);
const PREPARING = new Set(['uploading', 'uploaded', 'probing', 'awaitingOptions']);
const STEPS = ['pick', 'details', 'process', 'done'];
const STATE_LABELS = {
    queued: 'Waiting to start',
    processing: 'Processing your video',
    validating: 'Checking the result',
    failed: 'Processing failed',
    cancelRequested: 'Cancelling',
    canceled: 'Upload canceled',
};
const TRANSFER_LABELS = {
    uploading: 'Upload not finished',
    uploaded: 'Upload complete',
    probing: 'Analyzing video',
    canceled: 'Canceled',
    failed: 'Failed',
};

export function showStage(stage) {
    dom.page.dataset.stage = stage;
    const current = STEPS.indexOf(stage);
    for (const step of dom.page.querySelectorAll('[data-step]')) {
        const index = STEPS.indexOf(step.dataset.step);
        step.toggleAttribute('data-complete', index < current);
        if (index === current) {
            step.setAttribute('aria-current', 'step');
        } else {
            step.removeAttribute('aria-current');
        }
    }
}

export function renderTransfer(loaded, total, startedAt) {
    const percent = total > 0 ? Math.floor((loaded / total) * 100) : 0;
    const elapsed = (performance.now() - startedAt) / 1000;
    const rate = elapsed > 0 ? loaded / elapsed : 0;
    const remaining = rate > 0 ? ` · ${formatDuration((total - loaded) / rate)} left` : '';
    dom.transferLabel.textContent = `Uploading ${percent}%`;
    dom.transferProgress.hidden = false;
    dom.transferProgress.value = percent;
    dom.transferDetail.textContent = `${formatBytes(loaded)} of ${formatBytes(total)} · ${formatBytes(rate)}/s${remaining}`;
    dom.commandStatus.textContent = 'You can fill in the details while the video uploads.';
}

export function renderJob(job, hasOptions) {
    const preparing = PREPARING.has(job.state);
    showStage(job.state === 'ready' ? 'done' : preparing ? 'details' : 'process');
    renderMedia(job);
    renderPanel(job, preparing);
    dom.donePanel.hidden = job.state !== 'ready';
    dom.cancel.hidden = !CANCELABLE.has(job.state);
    dom.cancel.disabled = false;
    dom.cancel.textContent = cancelLabel(job.state);
    dom.choices.hidden = job.state !== 'awaitingOptions';
    dom.start.disabled = !(job.state === 'awaitingOptions' && hasOptions);
    if (job.state === 'ready') {
        renderDone(job);
    }
}

function cancelLabel(state) {
    if (state === 'uploading') {
        return 'Cancel upload';
    }
    return PREPARING.has(state) ? 'Discard upload' : 'Cancel processing';
}

function renderMedia(job) {
    dom.fileName.textContent ||= job.fileName ?? '';
    const label = TRANSFER_LABELS[job.state] ?? 'Upload complete';
    dom.transferLabel.textContent = label;
    dom.transferProgress.hidden = job.state !== 'probing';
    dom.transferProgress.removeAttribute('value');
    dom.transferDetail.textContent = job.state === 'uploading' ? 'Cancel this upload and start again.' : '';
    if (job.state === 'awaitingOptions') {
        dom.commandStatus.textContent = 'Ready when you are.';
    } else if (job.state === 'probing' || job.state === 'uploaded') {
        dom.commandStatus.textContent = 'Analyzing your video…';
    }
}

function renderPanel(job, preparing) {
    dom.jobPanel.hidden = job.state === 'ready' || (preparing && !job.error);
    dom.jobState.textContent = STATE_LABELS[job.state] ?? '';
    dom.jobDetail.textContent = job.stage ?? '';
    dom.jobProgress.hidden = job.state === 'failed' || job.state === 'canceled';
    if (typeof job.progress === 'number') {
        dom.jobProgress.value = job.progress;
    } else {
        dom.jobProgress.removeAttribute('value');
    }
    showJobError(job.error);
    renderWarnings(dom.jobWarnings, job.warnings);
    dom.retry.hidden = !(job.state === 'failed' || job.state === 'canceled');
    dom.retry.disabled = false;
}

function renderDone(job) {
    dom.jobPreview.href = `/manage/content/edit?id=${encodeURIComponent(job.projectId)}`;
    dom.poster.src = `/thumb?id=${encodeURIComponent(job.projectId)}`;
    dom.poster.hidden = false;
    dom.preview.hidden = true;
    renderWarnings(dom.doneWarnings, job.warnings);
    dom.doneHeading.focus();
}

function renderWarnings(list, warnings = []) {
    list.replaceChildren(...warnings.map((text) => el('li', { text })));
    list.hidden = warnings.length === 0;
}

export function showJobError(message) {
    dom.jobError.textContent = message ?? '';
    dom.jobError.hidden = !message;
    if (message) {
        dom.jobPanel.hidden = false;
    }
}
