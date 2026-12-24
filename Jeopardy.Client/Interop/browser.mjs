// Browser APIs that NetWasm.UI doesn't wrap: WebSocket and localStorage.

export function openSocket(url, protocol) {
    const socket = new WebSocket(url, protocol);
    socket.binaryType = "arraybuffer";
    return socket;
}

function listen(target, event, handler) {
    target.addEventListener(event, handler);
    return { dispose() { target.removeEventListener(event, handler); } };
}

export function onOpen(socket, handler) {
    return listen(socket, "open", () => handler());
}

export function onMessage(socket, handler) {
    return listen(socket, "message", e => handler(new Uint8Array(e.data)));
}

export function onClose(socket, handler) {
    return listen(socket, "close", () => handler());
}

export function send(socket, data) {
    if (socket.readyState === WebSocket.OPEN) socket.send(data);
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
