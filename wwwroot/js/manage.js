(() => {
    'use strict';

    const focusTarget = document.querySelector('[data-focus-on-load], .invalid');
    focusTarget?.focus();

    for (const form of document.querySelectorAll('form[data-thumbnail-form]')) {
        form.addEventListener('submit', (event) => {
            event.preventDefault();
            replaceThumbnail(form);
        });
    }

    async function replaceThumbnail(form) {
        const input = form.querySelector('input[type="file"]');
        const button = form.querySelector('button[type="submit"]');
        const statusText = form.querySelector('[data-thumbnail-status]');
        const file = input.files[0];
        if (!file) {
            statusText.textContent = 'Choose a JPEG image first.';
            input.focus();
            return;
        }

        button.disabled = true;
        statusText.textContent = 'Uploading thumbnail…';
        try {
            const projectId = form.dataset.projectId;
            const response = await fetch(`/api/projects/${encodeURIComponent(projectId)}/thumbnail`, {
                method: 'PUT',
                credentials: 'same-origin',
                headers: {
                    'Content-Type': file.type || 'application/octet-stream',
                    RequestVerificationToken: tokenFrom(form),
                },
                body: file,
            });
            if (!response.ok) {
                throw new Error(await problemDetail(response));
            }

            statusText.textContent = 'Thumbnail replaced.';
            refreshThumbnail(projectId);
        } catch (error) {
            statusText.textContent = error.message;
        } finally {
            button.disabled = false;
        }
    }

    function tokenFrom(form) {
        return form.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';
    }

    function refreshThumbnail(projectId) {
        const image = document.querySelector('[data-thumbnail-image]');
        if (!image) {
            window.location.reload();
            return;
        }

        image.src = `/thumb?id=${encodeURIComponent(projectId)}&v=${Date.now()}`;
    }

    async function problemDetail(response) {
        const fallback = `Upload failed (${response.status}).`;
        const text = await response.text();
        try {
            const body = JSON.parse(text);
            return body.detail || body.title || fallback;
        } catch {
            return fallback;
        }
    }
})();
