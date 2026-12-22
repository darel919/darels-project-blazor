import { checkbox, el, fieldset, note } from '../elements.js';
import { normalizedKeys } from '../api.js';

const AUDIO_MODE_LABELS = {
    aac: 'Convert to AAC (recommended)',
    original: 'Keep original audio codec',
    ac3: 'Convert to AC-3',
};

export function audioModeFieldset(data) {
    if (!data.options.isSurround51) {
        return null;
    }
    const unavailable = normalizedKeys(data.options.unavailableAudioModes ?? {});
    const modes = [...new Set([...data.options.audioModes, ...Object.keys(unavailable)])];
    const radios = modes.map((mode) => {
        const reason = unavailable[mode];
        return el('label', { class: 'check' }, [
            el('input', { type: 'radio', name: 'audioMode', value: mode, checked: mode === data.defaults.audioMode && reason === undefined, disabled: reason !== undefined }),
            el('span', { text: AUDIO_MODE_LABELS[mode] ?? mode }),
            reason ? el('span', { class: 'hint', text: `Unavailable: ${reason}` }) : null,
        ]);
    });
    return fieldset('Audio (5.1 source)', [note('Keep original is offered only when this server can pass the source codec through.'), ...radios]);
}

export function audioTrackFieldset(data) {
    const tracks = data.source.audio ?? [];
    if (tracks.length === 0) {
        return fieldset('Audio tracks', [note('This source has no audio track.')]);
    }
    const chosen = new Set(data.defaults.audioStreamIndexes);
    return fieldset('Audio tracks', tracks.map((track) => checkbox({
        name: 'audioStream',
        value: track.index,
        checked: chosen.has(track.index),
        label: `Track ${track.index}: ${track.language || 'language unknown'} · ${track.codec} · ${track.channelLayout || `${track.channels} channels`}${track.title ? ` · ${track.title}` : ''}`,
    })));
}

export function subtitleFieldset(data) {
    const tracks = data.source.subtitles ?? [];
    if (tracks.length === 0) {
        return null;
    }
    const chosen = new Set(data.defaults.subtitleStreamIndexes);
    return fieldset('Subtitles', tracks.map((track) => checkbox({
        name: 'subtitleStream',
        value: track.index,
        checked: chosen.has(track.index),
        label: subtitleLabel(track),
    })));
}

export function outroFieldset(data) {
    return fieldset('Outro', [checkbox({
        name: 'includeOutro',
        value: 'true',
        checked: data.defaults.includeOutro,
        label: 'Add the outro that matches the video orientation',
    })]);
}

function subtitleLabel(track) {
    const flags = [
        track.isForced ? 'forced' : null,
        track.isDefault ? 'default' : null,
        track.isText ? null : 'image-based',
    ].filter(Boolean);
    const details = [track.language || 'language unknown', track.codec, ...flags];
    return `${details.join(' · ')}${track.title ? ` · ${track.title}` : ''}`;
}
