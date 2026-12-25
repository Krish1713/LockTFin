// Embedded inside the export's closure by connect.py. Native host bridge.
const send = message => window.chrome.webview.postMessage(message);
const key = exe => exe.toLowerCase();
const boot = JSON.parse(new TextDecoder().decode(
    Uint8Array.from(atob("__BOOT_DATA__"), c => c.charCodeAt(0))));
const saved = boot.saved || {};
let endedCheat = saved.endedCheat || null;
let suggestions = [];
let previous = "", lastSaved = "";
let day = getLocalDateKey();

// WebView2 fills the whole client area, so forward only blank header space and
// the outer resize strip. Leave buttons, tabs, links, dialogs and scroll gestures alone.
let maximized = false, dragOrigin = null;
const frame = (name, edge = 0) => send({type:"frame", name, edge});
const headerSpace = target => target.closest(".app-header") &&
    !target.closest("button, a, input, select, [role=tablist]");
const edgeCursors = ["", "ew-resize", "ew-resize", "ns-resize", "nwse-resize",
    "nesw-resize", "ns-resize", "nesw-resize", "nwse-resize"];
function resizeEdge(event) {
    if (maximized || document.querySelector("dialog[open]")) return 0;
    const side = event.clientX < 6 ? 1 : event.clientX >= innerWidth - 6 ? 2 : 0;
    const vertical = event.clientY < 6 ? 3 : event.clientY >= innerHeight - 6 ? 6 : 0;
    return side + vertical; // Windows WMSZ_* values
}
document.addEventListener("mousedown", event => {
    if (event.button !== 0) return;
    const edge = resizeEdge(event);
    if (edge) {
        event.preventDefault();
        frame("resize", edge);
    } else if (headerSpace(event.target)) {
        event.preventDefault();
        dragOrigin = [event.screenX, event.screenY];
    }
});
document.addEventListener("mousemove", event => {
    if (!(event.buttons & 1)) dragOrigin = null;
    document.documentElement.style.cursor = edgeCursors[resizeEdge(event)];
    if (dragOrigin && Math.hypot(event.screenX-dragOrigin[0], event.screenY-dragOrigin[1]) >= 3) {
        dragOrigin = null;
        frame("drag");
    }
});
document.addEventListener("mouseup", event => {
    dragOrigin = null;
    if (event.button === 2 && headerSpace(event.target)) frame("menu");
});
document.addEventListener("dblclick", event => {
    if (event.button === 0 && headerSpace(event.target)) frame("toggle");
});

function card(entry) {
    const template = DEFAULT_APPS.find(item => item.name === entry.name);
    return {
        ...entry,
        id: template?.id || "detected-" + encodeURIComponent(key(entry.exe)).replaceAll("'", "%27"),
        detail: template?.detail || entry.detail || entry.exe,
        blocked: false,
        custom: false
    };
}

const initialApps = [];
for (const app of saved.apps || []) {
    if (!app || typeof app.exe !== "string" || typeof app.name !== "string" ||
        !CATEGORIES.includes(app.category) || !/^[\w%.+-]+$/.test(app.id) ||
        initialApps.some(a => key(a.exe) === key(app.exe))) continue;
    initialApps.push({...app, blocked: app.blocked === true});
}

function applySuggestions(found) {
    suggestions = found.map(card);
    const manual = state.apps.filter(app => app.custom);
    const listed = new Map(state.apps.map(app => [key(app.exe), app]));
    const next = manual.slice();
    for (const entry of suggestions) {
        const existing = listed.get(key(entry.exe));
        if (!existing?.custom) next.push({...entry, blocked: !!existing?.blocked});
    }
    // A partial scan may miss a previously configured installation.
    for (const app of state.apps) {
        if (!next.some(x => key(x.exe) === key(app.exe))) next.push(app);
    }
    state.apps = next;
    renderSelectionView();
    renderFocusView();
}

