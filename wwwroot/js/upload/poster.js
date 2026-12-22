import { api } from './api.js';
import { dom } from './dom.js';
import { session } from './session.js';

export async function sendPoster() {
    const image = dom.posterFile.files[0];
    const projectId = session.projectId ?? session.job?.projectId;
    if (!image || !projectId) {
        return;
    }

    dom.posterStatus.textContent = 'Uploading thumbnail…';
    try {
        await api(`/api/projects/${encodeURIComponent(projectId)}/thumbnail`, {
            method: 'PUT',
            headers: { 'Content-Type': image.type },
            body: image,
        });
        dom.posterStatus.textContent = 'Thumbnail saved.';
    } catch (error) {
        dom.posterStatus.textContent = `Thumbnail not saved: ${error.message}`;
    }
}
