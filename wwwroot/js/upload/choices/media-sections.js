import { checkbox, checkedValues, el, fieldset, note } from '../elements.js';
import { normalizedKeys } from '../api.js';
import { dynamicRangeLabel, formatBytes, formatDuration, orientation } from '../format.js';

const VIDEO_CODEC_LABELS = {
    compatible: 'Compatible H.264 (recommended)',
    hevc: 'Efficient HEVC (H.265), with an H.264 copy for compatibility',
    av1: 'Experimental AV1 (slow), with an H.264 copy for compatibility',
};
const HDR_AV1_NOTE = 'HDR output is not available with AV1 output. Choose Compatible or HEVC to add HDR.';

export function sourceSummary(source) {
    const video = source.video;
    return el('section', { class: 'source-summary', 'aria-label': 'Source' }, [
        el('p', { text: `${String(video.codec).toUpperCase()} · ${video.displayWidth}×${video.displayHeight} · ${orientation(video.displayWidth, video.displayHeight)}` }),
        el('p', { text: `Duration ${formatDuration(source.durationSeconds)} · ${formatBytes(source.sizeBytes)}` }),
        video.displayAspectRatio ? el('p', { text: `Aspect ratio ${video.displayAspectRatio}` }) : null,
        el('p', { text: `Dynamic range: ${dynamicRangeLabel(String(video.hdr ?? 'unknown'))}` }),
    ]);
}

export function qualityFieldset(data) {
    const estimate = el('p', { class: 'estimate', 'aria-live': 'polite' });
    const group = fieldset('Quality', []);
    const refresh = () => {
        estimate.textContent = estimateText(data, checkedValues(group, 'quality'));
    };
    for (const size of data.options.sizes) {
        group.append(checkbox({ name: 'quality', value: size.presetName, checked: size.selected, label: qualityLabel(size), onChange: refresh }));
    }
    group.append(estimate, note('Each bitrate is a video encoding cap for that size, not a guarantee of total bandwidth.'));
    refresh();
    return group;
}

export function videoCodecFieldset(data) {
    const unavailable = normalizedKeys(data.options.unavailableVideoCodecs ?? {});
    const codecs = [...new Set([...(data.options.videoCodecs ?? []), ...Object.keys(unavailable)])];
    const radios = codecs.map((codec) => {
        const reason = unavailable[codec];
        return el('label', { class: 'check' }, [
            el('input', { type: 'radio', name: 'videoCodec', value: codec, checked: codec === data.defaults.videoCodec && reason === undefined, disabled: reason !== undefined }),
            el('span', { text: VIDEO_CODEC_LABELS[codec] ?? codec }),
            reason ? el('span', { class: 'hint', text: `Unavailable: ${reason}` }) : null,
        ]);
    });
    return fieldset('Video codec', [note('HEVC and AV1 also encode an H.264 copy, so they take longer and use more storage.'), ...radios]);
}

export function hdrFieldset(data) {
    const kind = String(data.source.video.hdr ?? 'unknown');
    if (kind === 'sdr') {
        return null;
    }
    if (kind === 'unknown') {
        return fieldset('HDR', [note('HDR could not be verified for this source, so no HDR option is offered.')]);
    }
    if (!data.options.hdrAvailable) {
        return fieldset('HDR', [note(data.options.hdrUnavailableReason || 'HDR output is not available on this server.')]);
    }
    return fieldset('HDR', [
        checkbox({
            name: 'hdr',
            value: 'true',
            checked: data.defaults.hdr,
            label: `Upload as HDR (${kind}). An SDR fallback is generated too.`,
        }),
        note(HDR_AV1_NOTE, { 'data-hdr-note': true, hidden: true }),
    ]);
}

function qualityLabel(size) {
    const suffix = size.default ? ' · default' : '';
    return `${size.presetName} · ${size.width}×${size.height} · ${size.preset.maxRateKbps} kbps video cap${suffix}`;
}

function estimateText(data, selectedNames) {
    const sizes = data.options.sizes;
    if (selectedNames.length === 0) {
        return 'Select at least one quality.';
    }
    const bitrateOf = (list) => list.reduce((total, size) => total + size.preset.videoBitrateKbps, 0);
    const baseline = bitrateOf(sizes.filter((size) => size.selected));
    const chosen = bitrateOf(sizes.filter((size) => selectedNames.includes(size.presetName)));
    const ratio = baseline > 0 ? chosen / baseline : 1;
    return `Estimated output: about ${formatBytes(data.options.estimatedOutputBytes * ratio)}. This is an estimate; the server validates the final job.`;
}
