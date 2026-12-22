export function formatBytes(bytes) {
    const units = ['B', 'KB', 'MB', 'GB', 'TB'];
    let value = bytes;
    let unit = 0;
    while (value >= 1024 && unit < units.length - 1) {
        value /= 1024;
        unit += 1;
    }
    return `${value.toFixed(unit === 0 ? 0 : 1)} ${units[unit]}`;
}

export function formatDuration(seconds) {
    const total = Math.round(seconds);
    const hours = Math.floor(total / 3600);
    const minutes = String(Math.floor((total % 3600) / 60)).padStart(2, '0');
    const secs = String(total % 60).padStart(2, '0');
    return hours > 0 ? `${hours}:${minutes}:${secs}` : `${Math.floor(total / 60)}:${secs}`;
}

export function orientation(width, height) {
    if (width === height) {
        return 'Square';
    }
    return height > width ? 'Portrait' : 'Landscape';
}

export function dynamicRangeLabel(kind) {
    if (kind === 'sdr') {
        return 'SDR';
    }
    return kind === 'unknown' ? 'not verified' : kind.toUpperCase();
}

export function titleFromFileName(name) {
    return name.replace(/\.[^.]+$/, '');
}

export function localDate(timestamp) {
    const date = new Date(timestamp);
    const pad = (value) => String(value).padStart(2, '0');
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export function recordedAtIso(value) {
    const [year, month, day] = value.split('-').map(Number);
    const offsetMinutes = -new Date(year, month - 1, day).getTimezoneOffset();
    const sign = offsetMinutes >= 0 ? '+' : '-';
    const absolute = Math.abs(offsetMinutes);
    const hours = String(Math.floor(absolute / 60)).padStart(2, '0');
    const minutes = String(absolute % 60).padStart(2, '0');
    return `${value}T00:00:00${sign}${hours}:${minutes}`;
}
