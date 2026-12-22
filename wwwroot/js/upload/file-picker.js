import { dom } from './dom.js';
import { session } from './session.js';
import { formatBytes, localDate, orientation, titleFromFileName } from './format.js';

const EXTENSIONS = /\.(mp4|m4v|mov|mkv|webm|avi|wmv|flv|mpeg|mpg|ts|m2ts)$/i;

export function listenForFiles(accept) {
    dom.file.addEventListener('change', () => offer(dom.file.files[0], accept));
    for (const type of ['dragenter', 'dragover']) {
        dom.dropzone.addEventListener(type, (event) => {
            event.preventDefault();
            dom.dropzone.classList.add('is-dragging');
        });
    }
    dom.dropzone.addEventListener('dragleave', () => dom.dropzone.classList.remove('is-dragging'));
    dom.dropzone.addEventListener('drop', (event) => {
        event.preventDefault();
        dom.dropzone.classList.remove('is-dragging');
        offer(event.dataTransfer.files[0], accept);
    });
    dom.preview.addEventListener('loadedmetadata', onPreviewReady);
    dom.preview.addEventListener('error', onPreviewFailed);
}

function offer(file, accept) {
    if (!file) {
        return;
    }
    if (!EXTENSIONS.test(file.name)) {
        dom.pageError.textContent = `${file.name} is not a supported video. Choose an MP4, MOV, MKV, WebM or M4V file.`;
        dom.pageError.hidden = false;
        dom.pageError.focus();
        dom.file.value = '';
        return;
    }
    dom.pageError.hidden = true;
    describe(file);
    accept(file);
}

function describe(file) {
    dom.title.value = titleFromFileName(file.name);
    dom.recordedOn.value = localDate(file.lastModified);
    dom.fileName.textContent = file.name;
    dom.fileInfo.textContent = formatBytes(file.size);
    session.previewUrl = URL.createObjectURL(file);
    dom.preview.src = session.previewUrl;
}

function onPreviewReady() {
    const { videoWidth: width, videoHeight: height } = dom.preview;
    dom.preview.hidden = false;
    dom.fileInfo.textContent += ` · ${width}×${height} · ${orientation(width, height)}`;
}

function onPreviewFailed() {
    dom.preview.hidden = true;
    dom.fileInfo.textContent += ' · No preview in this browser';
}
