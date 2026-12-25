// Add desktop-only controls without taking space from the exported header.
const header = document.querySelector(".app-header");
const controls = document.createElement("div");
controls.className = "window-controls";
controls.setAttribute("role", "group");
controls.setAttribute("aria-label", "Window controls");
const controlStyle = document.createElement("style");
controlStyle.textContent = `
/* Keep the teal artwork visible when the active session uses a teal header. */
body.is-focus-mode .brand-mark {
  background:#faf9f5; border-radius:6px; box-shadow:0 0 0 3px #faf9f5;
}
.window-controls {
  position:absolute; top:50%; right:10px;
  display:flex; padding:3px; gap:2px; align-items:center;
  border:1px solid color-mix(in srgb,var(--fg) 17%,transparent);
  background:color-mix(in srgb,var(--surface) 52%,transparent);
  backdrop-filter:blur(16px); border-radius:13px;
  box-shadow:0 3px 14px rgba(0,0,0,.07);
  transform:translateY(calc(-50% - 4px)); opacity:0; pointer-events:none;
  transition:opacity 140ms ease,transform 160ms ease;
}
.window-controls.is-near, .window-controls:has(:focus-visible) {
  transform:translateY(-50%); opacity:1; pointer-events:auto;
}
.window-controls button {
  color:var(--fg); background:transparent; width:36px; height:31px;
  padding:0; border:0; border-radius:9px;
  display:grid; place-items:center; cursor:pointer;
  transition:background-color 120ms ease,color 120ms ease;
}
.window-controls button:hover, .window-controls button:focus-visible {
  background:color-mix(in srgb,var(--fg) 12%,transparent);
}
.window-controls button:focus-visible {outline:2px solid var(--accent); outline-offset:-2px;}
.window-controls button[data-window=close]:hover {background:#c53743; color:white;}
.window-controls button:active {transform:scale(.94);}
.window-controls svg {display:block; width:16px; height:16px; pointer-events:none;}
@media (max-width:1420px) {
  .window-controls {top:calc(100% + 24px);background:color-mix(in srgb,var(--surface) 78%,transparent);}
}
@media (prefers-reduced-motion:reduce) {
  .window-controls, .window-controls button {transition:none;}
}`;
document.head.append(controlStyle);
const expandIcon = "M2.5 6V2.5H6 M10 2.5H13.5V6 M13.5 10V13.5H10 M6 13.5H2.5V10";
const shrinkIcon = "M2 6H6V2 M10 2V6H14 M14 10H10V14 M6 14V10H2";
function addControl(name, label, icon) {
    const button = document.createElement("button");
    button.type = "button";
    button.dataset.window = name;
    button.title = label;
    button.setAttribute("aria-label", label);
    button.innerHTML = `<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.45"
        stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${icon}"/></svg>`;
    button.addEventListener("click", () => frame(name));
    controls.append(button);
    return button;
}
addControl("minimize", "Minimize", "M2.5 8H13.5");
const fullButton = addControl("fullscreen", "Enter fullscreen (F11)", expandIcon);
addControl("close", "Close (Alt+F4)", "M3 3L13 13 M3 13L13 3");
header.append(controls);

let fullscreen = false;
function syncWindow(data) {
    maximized = data.maximized;
    fullscreen = data.fullscreen;
    fullButton.title = fullscreen ? "Exit fullscreen (Esc)" : "Enter fullscreen (F11)";
    fullButton.setAttribute("aria-label", fullButton.title);
    fullButton.querySelector("path").setAttribute("d", fullscreen ? shrinkIcon : expandIcon);
}
function hideControls() { controls.classList.remove("is-near"); }
document.addEventListener("pointermove", event => {
    const near = event.clientX >= innerWidth - 160 &&
        event.clientY <= header.offsetHeight + (innerWidth <= 1420 ? 50 : 0);
    controls.classList.toggle("is-near", near && !document.querySelector("dialog[open]"));
});
document.documentElement.addEventListener("pointerleave", hideControls);
window.addEventListener("blur", hideControls);
window.addEventListener("keydown", event => {
    if (event.repeat || document.querySelector("dialog[open]")) return;
    if (event.key === "F11" || (fullscreen && event.key === "Escape")) {
        event.preventDefault();
        frame("fullscreen");
    }
});
