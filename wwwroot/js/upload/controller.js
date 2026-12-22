import { api, postAction, postJson } from './api.js';
import { readChoices, renderChoices, showChoiceError } from './choices/form.js';
import { autosaveDetails, detailsPayload, saveDetails } from './details.js';
import { dom } from './dom.js';
import { listenForFiles } from './file-picker.js';
import { sendPoster } from './poster.js';
import { session } from './session.js';
import { UploadAborted, uploadFile } from './transfer.js';
import { openStream, refreshJob, startPolling, stopWatching } from './transport.js';
import { TERMINAL, renderJob, showJobError, showStage } from './view.js';

export function start() {
    if (!dom.page) {
        return;
    }

    listenForFiles(beginUpload);
    dom.form.addEventListener('change', autosaveDetails);
    dom.form.addEventListener('submit', (event) => event.preventDefault());
    dom.posterFile.addEventListener('change', sendPoster);
    dom.start.addEventListener('click', startProcessing);
    dom.cancel.addEventListener('click', onCancelClick);
    dom.retry.addEventListener('click', retryJob);
    const jobId = dom.page.dataset.jobId;
    showStage(dom.page.dataset.stage);
    if (jobId) {
        session.jobId = jobId;
        watchJob(jobId);
    }
}

async function beginUpload(file) {
    showStage('details');
    let created;
    try {
        created = await postJson('/api/uploads', { ...detailsPayload(), fileName: file.name, size: file.size });
    } catch (error) {
        showStage('pick');
        dom.file.value = '';
        dom.pageError.textContent = error.message;
        dom.pageError.hidden = false;
        dom.pageError.focus();
        return;
    }

    session.jobId = created.jobId;
    session.projectId = created.projectId;
    sendPoster();
    dom.cancel.hidden = false;
    history.replaceState(null, '', `${location.pathname}?job=${encodeURIComponent(created.jobId)}`);
    await transferContent(created.jobId, file);
}

async function transferContent(jobId, file) {
    try {
        await uploadFile(jobId, file);
    } catch (error) {
        if (error instanceof UploadAborted) {
            await cancelJob(jobId);
        } else {
            showJobError(error.message);
        }
        return;
    }

    await autosaveDetails();
    await watchJob(jobId);
}

async function watchJob(jobId) {
    stopWatching();
    session.watching = true;
    openStream(jobId, applyJob);
    try {
        await refreshJob(jobId, applyJob);
    } catch (error) {
        showJobError(error.message);
        startPolling(jobId, applyJob);
    }
}

function applyJob(job) {
    if (session.job && Date.parse(job.updatedAt) < Date.parse(session.job.updatedAt)) {
        return;
    }
    session.job = job;
    renderJob(job, session.options !== null);
    if (job.state === 'awaitingOptions' && session.optionsFor !== job.id) {
        loadOptions(job.id);
    }
    if (TERMINAL.has(job.state) || job.state === 'awaitingOptions') {
        stopWatching();
    }
}

async function loadOptions(jobId) {
    session.optionsFor = jobId;
    try {
        session.options = await api(`/api/jobs/${encodeURIComponent(jobId)}/options`);
        renderChoices(session.options);
        dom.start.disabled = false;
    } catch (error) {
        session.optionsFor = null;
        showJobError(error.message);
    }
}

async function startProcessing() {
    if (!dom.form.reportValidity()) {
        return;
    }
    const choices = readChoices();
    if (!choices) {
        return;
    }

    dom.start.disabled = true;
    try {
        await saveDetails();
        await postJson(`/api/jobs/${encodeURIComponent(session.jobId)}/choices`, choices);
    } catch (error) {
        dom.start.disabled = false;
        showChoiceError(error.message);
        return;
    }

    await watchJob(session.jobId);
}

async function cancelJob(jobId) {
    try {
        await postAction(`/api/jobs/${encodeURIComponent(jobId)}/cancel`);
    } catch (error) {
        dom.cancel.disabled = false;
        showJobError(error.message);
        return;
    }

    await watchJob(jobId);
}

function onCancelClick() {
    dom.cancel.disabled = true;
    if (session.upload) {
        session.upload.abort();
        return;
    }
    cancelJob(session.jobId);
}

async function retryJob() {
    dom.retry.disabled = true;
    try {
        await postAction(`/api/jobs/${encodeURIComponent(session.jobId)}/retry`);
        session.job = null;
        session.options = null;
        session.optionsFor = null;
        await watchJob(session.jobId);
    } catch (error) {
        dom.retry.disabled = false;
        showJobError(error.message);
    }
}
