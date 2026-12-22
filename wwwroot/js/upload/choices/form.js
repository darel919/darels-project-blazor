import { dom } from '../dom.js';
import { session } from '../session.js';
import { checkedValues, el } from '../elements.js';
import { hdrFieldset, qualityFieldset, sourceSummary, videoCodecFieldset } from './media-sections.js';
import { audioModeFieldset, audioTrackFieldset, outroFieldset, subtitleFieldset } from './track-sections.js';

export function renderChoices(data) {
    const form = el('form', { id: 'choices-form', class: 'manage-form', 'aria-label': 'Processing options' }, [
        el('div', { id: 'choices-error', class: 'alert', role: 'alert', tabindex: '-1', hidden: true }),
        sourceSummary(data.source),
        qualityFieldset(data),
        videoCodecFieldset(data),
        hdrFieldset(data),
        audioModeFieldset(data),
        audioTrackFieldset(data),
        subtitleFieldset(data),
        outroFieldset(data),
        warningsList(data.options.warnings ?? []),
    ]);
    form.addEventListener('submit', (event) => event.preventDefault());
    form.addEventListener('change', (event) => {
        if (event.target.name === 'videoCodec') {
            syncHdrWithCodec(form);
        }
    });
    syncHdrWithCodec(form);
    dom.choices.replaceChildren(form);
}

export function readChoices() {
    const form = dom.choices.querySelector('form');
    const choices = collectChoices(form);
    if (choices.presetNames.length === 0) {
        showChoiceError('Select at least one quality.', form.querySelector('input[name="quality"]'));
        return null;
    }
    return choices;
}

export function showChoiceError(message, focusTarget) {
    const box = dom.choices.querySelector('#choices-error');
    box.textContent = message;
    box.hidden = false;
    (focusTarget ?? box).focus();
}

function warningsList(warnings) {
    return warnings.length === 0 ? null : el('ul', { class: 'warnings' }, warnings.map((text) => el('li', { text })));
}

function syncHdrWithCodec(form) {
    const av1 = checkedValues(form, 'videoCodec')[0] === 'av1';
    const hdr = form.querySelector('input[name="hdr"]');
    if (hdr) {
        hdr.disabled = av1;
        if (av1) {
            hdr.checked = false;
        }
    }
    const hdrNote = form.querySelector('[data-hdr-note]');
    if (hdrNote) {
        hdrNote.hidden = !av1;
    }
}

function collectChoices(form) {
    const defaults = session.options.defaults;
    return {
        presetNames: checkedValues(form, 'quality'),
        videoCodec: checkedValues(form, 'videoCodec')[0] ?? defaults.videoCodec,
        hdr: checkedValues(form, 'hdr').length > 0,
        audioMode: checkedValues(form, 'audioMode')[0] ?? defaults.audioMode,
        audioStreamIndexes: checkedValues(form, 'audioStream').map(Number),
        subtitleStreamIndexes: checkedValues(form, 'subtitleStream').map(Number),
        includeOutro: checkedValues(form, 'includeOutro').length > 0,
    };
}
