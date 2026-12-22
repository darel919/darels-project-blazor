export function el(tag, props = {}, children = []) {
    const node = document.createElement(tag);
    for (const [key, value] of Object.entries(props)) {
        if (value === undefined || value === null || value === false) {
            continue;
        }
        if (key === 'text') {
            node.textContent = String(value);
        } else if (key === 'on') {
            for (const [type, handler] of Object.entries(value)) {
                node.addEventListener(type, handler);
            }
        } else {
            node.setAttribute(key, value === true ? '' : String(value));
        }
    }
    node.append(...children.filter(Boolean));
    return node;
}

export function checkedValues(scope, name) {
    return [...scope.querySelectorAll(`input[name="${name}"]:checked`)].map((input) => input.value);
}

export function fieldset(title, children) {
    return el('fieldset', { class: 'field' }, [el('legend', { text: title }), ...children]);
}

export function note(text, props = {}) {
    return el('p', { class: 'hint', text, ...props });
}

export function checkbox({ name, value, checked = false, label, onChange }) {
    return el('label', { class: 'check' }, [
        el('input', { type: 'checkbox', name, value: String(value), checked, on: onChange ? { change: onChange } : null }),
        el('span', { text: label }),
    ]);
}
