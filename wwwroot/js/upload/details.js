import { api, JSON_HEADERS } from './api.js';
import { dom } from './dom.js';
import { session } from './session.js';
import { recordedAtIso } from './format.js';

export function detailsPayload() {
    return {
        title: dom.title.value.trim(),
        description: dom.description.value.trim(),
        categoryId: dom.category.value,
        creator: dom.creator.value.trim(),
        recordedAt: recordedAtIso(dom.recordedOn.value),
    };
}

export async function saveDetails() {
    await api(`/api/jobs/${encodeURIComponent(session.jobId)}/details`, {
        method: 'PUT',
        headers: JSON_HEADERS,
        body: JSON.stringify(detailsPayload()),
    });
    dom.commandStatus.textContent = 'Details saved';
}

export async function autosaveDetails() {
    if (!session.jobId || !dom.form.checkValidity()) {
        return;
    }
    try {
        await saveDetails();
    } catch (error) {
        dom.commandStatus.textContent = error.message;
    }
}
