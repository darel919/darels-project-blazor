export const JSON_HEADERS = { 'Content-Type': 'application/json' };

export function token() {
    return document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';
}

export function problemFrom(text, status) {
    const fallback = `Request failed (${status}).`;
    try {
        const body = JSON.parse(text);
        return body.detail || body.title || fallback;
    } catch {
        return fallback;
    }
}

export async function api(path, options = {}) {
    const response = await fetch(path, {
        credentials: 'same-origin',
        ...options,
        headers: { Accept: 'application/json', RequestVerificationToken: token(), ...options.headers },
    });
    const text = await response.text();
    if (!response.ok) {
        throw new Error(problemFrom(text, response.status));
    }
    return text ? JSON.parse(text) : null;
}

export function postJson(path, body) {
    return api(path, { method: 'POST', headers: JSON_HEADERS, body: JSON.stringify(body) });
}

export function postAction(path) {
    return api(path, { method: 'POST' });
}

export function normalizedKeys(object) {
    return Object.fromEntries(Object.entries(object).map(([key, value]) => [key.toLowerCase(), value]));
}
