// Browser APIs that NetWasm.UI doesn't wrap: WebSocket and localStorage.

export function openSocket(url) {
    return new WebSocket(url);
}

function listen(target, event, handler) {
    target.addEventListener(event, handler);
    return { dispose() { target.removeEventListener(event, handler); } };
}

export function onOpen(socket, handler) {
    return listen(socket, "open", () => handler());
}

export function onMessage(socket, handler) {
    return listen(socket, "message", e => handler(e.data));
}

export function onClose(socket, handler) {
    return listen(socket, "close", () => handler());
}

export function send(socket, text) {
    if (socket.readyState === WebSocket.OPEN) socket.send(text);
}

export function close(socket) {
    socket.close();
}

export function loadItem(key) {
    return localStorage.getItem(key);
}

export function saveItem(key, value) {
    localStorage.setItem(key, value);
}
