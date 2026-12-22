import { token, problemFrom } from './api.js';
import { session } from './session.js';
import { renderTransfer } from './view.js';

export class UploadAborted extends Error {}

export function uploadFile(jobId, file) {
    const transfer = sendContent(jobId, file);
    session.upload = transfer;
    window.addEventListener('beforeunload', warnBeforeUnload);
    return transfer.done.finally(() => {
        session.upload = null;
        window.removeEventListener('beforeunload', warnBeforeUnload);
    });
}

function sendContent(jobId, file) {
    const xhr = new XMLHttpRequest();
    const startedAt = performance.now();
    const done = new Promise((resolve, reject) => {
        xhr.upload.addEventListener('progress', (event) => {
            if (event.lengthComputable) {
                renderTransfer(event.loaded, event.total, startedAt);
            }
        });
        xhr.addEventListener('load', () => {
            if (xhr.status >= 200 && xhr.status < 300) {
                resolve();
            } else {
                reject(new Error(problemFrom(xhr.responseText, xhr.status)));
            }
        });
        xhr.addEventListener('error', () => reject(new Error('The upload was interrupted. Check your connection, then cancel and start again.')));
        xhr.addEventListener('abort', () => reject(new UploadAborted()));
    });
    xhr.open('PUT', `/api/uploads/${encodeURIComponent(jobId)}/content`);
    xhr.setRequestHeader('Accept', 'application/json');
    xhr.setRequestHeader('RequestVerificationToken', token());
    xhr.setRequestHeader('Content-Type', file.type || 'application/octet-stream');
    xhr.send(file);
    return { done, abort: () => xhr.abort() };
}

function warnBeforeUnload(event) {
    event.preventDefault();
    event.returnValue = '';
}
