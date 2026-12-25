// All settings and recovery state live in the same atomic local snapshot.
const byId = id => document.getElementById(id);
const defaults = () => ({enabled:false, delay:5, max:4, hash:null});
let protection = {...defaults(), ...saved.protection};
let milestones = saved.milestones || {};
let lock = null, trialPending = false, startup = boot.startup;
let pendingKey = null, holdTimer, checkingKey = false;
const guard = document.createElement("dialog");
guard.className = "modal-dialog";
guard.id = "guard";
guard.setAttribute("aria-labelledby","guardTitle");
guard.innerHTML = `<div class="modal-header"><h2 class="modal-title" id="guardTitle"></h2>
<button class="modal-close" id="dismissGuard" aria-label="Close">×</button></div>
<div class="modal-body" id="guardBody"></div><div class="modal-footer" id="guardActions"></div>`;
document.body.append(guard);
byId("dismissGuard").onclick = () => guard.close();
guard.onclose = () => {
    if (guard.open) return; // A new dialog may already be using this element.
    clearInterval(holdTimer);
    pendingKey = null;
    checkingKey = false;
    byId("guardBody").replaceChildren();
    byId("guardActions").replaceChildren();
};
const style = document.createElement("style");
style.textContent = `
#guard .modal-footer,.guard-row{display:flex;gap:var(--space-3);flex-wrap:wrap;align-items:center}
#guard .field,#guard select,#hardOptions select{min-width:0;max-width:100%}
#guard .setting-desc,#hardOptions .setting-desc{line-height:1.5}
#guard .btn{white-space:normal;min-height:40px;height:auto;padding-block:10px}
#guard #code{font:600 17px/1.6 Consolas,monospace;letter-spacing:.04em;overflow-wrap:anywhere;user-select:text}
#guard #hold{touch-action:none;user-select:none}
#guard #waitTime{font-size:36px;font-weight:650;letter-spacing:-.04em;font-variant-numeric:tabular-nums}
#hardOptions .field{flex:1;min-width:118px}
#hardOptions .setting-row{padding-bottom:0;border:0}
#hardStats{display:flex;flex-wrap:wrap;gap:var(--space-4);justify-content:space-between}
#guard .setting-group-block:last-child{padding-bottom:0;border:0}
#guard .field input{width:100%}
#guard button:disabled,#settingsDialog button:disabled,[inert]{opacity:.58}
#guard .modal-close{font-size:22px}
`;
document.head.append(style);

function switchRow(id, label, desc) {
    return `<div class="setting-row"><div class="setting-copy">
        <span class="setting-label">${label}</span><span class="setting-desc" id="${id}Note">${desc}</span></div>
        <button type="button" class="setting-switch" id="${id}" role="switch" aria-checked="false" aria-label="${label}">
        <span class="switch-track"><span class="switch-knob"></span></span></button></div>`;
}
el.btnSettingStrictLock.closest(".setting-row").insertAdjacentHTML("afterend",
    switchRow("hardMode","Hardcore Mode","Lock your session and app list until time runs out. Emergency unlock stays available.") +
    `<div class="setting-group-block" id="hardOptions" hidden>
    <div class="guard-row"><div class="field"><label for="hardDelay">Unlock delay</label><select id="hardDelay">
    ${[1,5,10,15].map(n=>`<option value="${n}">${n} min</option>`).join("")}</select></div>
    <div class="field"><label for="hardMax">Session limit</label><select id="hardMax">
    ${[4,8,12,25].map(n=>`<option value="${n}">${n} hours</option>`).join("")}</select></div></div>
    <div class="setting-row"><div class="setting-copy"><span class="setting-label">Recovery key</span>
    <span class="setting-desc" id="keyStatus"></span></div><button class="btn btn-secondary" id="createKey">Create key</button></div>
    <span class="setting-desc">Changing the schedule or limit turns Auto off. Confirm Auto again in Clock to lock future sessions.</span>
    <button class="btn btn-secondary" id="trial">Try a 2-minute lock</button></div>` +
    switchRow("startup","Open at sign-in","Start in the Windows tray and resume unexpired sessions on this PC."));
byId("startup").onclick = () => send({type:"startup",name:startup ? "off":"on"});
byId("hardMode").onclick = () => {
    if (state.isFocusMode) return;
    protection.enabled = !protection.enabled;
    if (protection.enabled) state.clockAutoEnabled = false;
    renderSettingsControls();
    renderFocusView();
};
byId("hardDelay").onchange = byId("hardMax").onchange = () => {
    if (state.isFocusMode) return;
    protection.delay = Number(byId("hardDelay").value);
    protection.max = Number(byId("hardMax").value);
    state.clockAutoEnabled = false;
    renderFocusView();
};
byId("createKey").onclick = () => { if (!state.isFocusMode) send({type:"newKey"}); };
byId("trial").onclick = () => {
    if (state.isFocusMode) return;
    closeSettingsDialog();
    confirmHardcore(false, true);
};
function renderProtectionSettings() {
    byId("hardMode").setAttribute("aria-checked",String(protection.enabled));
    byId("startup").setAttribute("aria-checked",String(startup));
    byId("hardOptions").hidden = !protection.enabled;
    byId("hardDelay").value = protection.delay;
    byId("hardMax").value = protection.max;
    byId("keyStatus").textContent = protection.hash ? "Ready for one immediate unlock." : "Create a key before starting a lock.";
    byId("createKey").textContent = protection.hash ? "Replace" : "Create key";
    for (const id of ["hardMode","hardDelay","hardMax","createKey","trial"]) byId(id).disabled = state.isFocusMode;
    byId("startup").disabled = !!lock;
}
function resetProtection() {
    protection = defaults();
    milestones = {};
    if (startup) send({type:"startup",name:"off"});
}
function dialog(title, content, actions = []) {
    byId("guardTitle").textContent = title;
    byId("guardBody").innerHTML = content;
    const footer = byId("guardActions");
    footer.replaceChildren();
    for (const [id,label,action,primary] of actions) {
        const button = document.createElement("button");
        button.id = id;
        button.className = "btn " + (primary ? "btn-primary" : "btn-secondary");
        button.textContent = label;
        button.onclick = action;
        footer.append(button);
    }
    if (!guard.open) guard.showModal();
}
const note = text => `<span class="setting-desc">${text}</span>`;
const back = ["guardBack","Cancel",()=>guard.close()];
function receiveProtection(data) {
    if (data.type === "startup") {
        startup = data.startup;
        renderProtectionSettings();
        if (data.error) byId("startupNote").textContent = data.error;
    }
    if (data.type === "newKey" && !state.isFocusMode && el.settingsDialog.open) {
        pendingKey = data.hash;
        dialog("Save your recovery key", note("Write this key down and keep it away from this PC. It can end one session immediately. You won’t be able to view it again.") +
            `<div id="code"></div>` + note("Saving replaces your previous key. If you lose it, the timed unlock still works."),
            [back,["saveKey","I saved my key",()=>{
                if (!pendingKey || state.isFocusMode) return;
                protection.hash = pendingKey;
                guard.close();
                persistState();
                renderSettingsControls();
            },true]]);
        byId("code").textContent = data.code;
    }
    if (data.type === "digest" && checkingKey && lock && byId("unlockCode")) {
        checkingKey = false;
        if (data.hash === protection.hash) unlock(true);
        else byId("keyError").textContent = "That key doesn’t match. Try again or use the timer.";
    }
    if (data.type === "emergency" && lock) emergency();
    if (data.type === "showFocus" && state.isFocusMode) switchTab("focus");
}

function canLock(end) {
    return protection.hash && end > Date.now() && end - Date.now() <= protection.max * 3600000;
}
function confirmHardcore(auto, trial = false) {
    if (state.isFocusMode || guard.open) return;
    const sched = getClockScheduleState();
    const timer = trial || state.focusModeType === "timer";
    const end = timer ? Date.now() + (trial ? 120 : state.totalSeconds)*1000 : manualClockEnd();
    const warning = !protection.hash ? "Create a recovery key in Settings first." :
        (auto && (sched.isFullDay || !state.scheduledDays.length)) ? "Select days and choose different start and stop times." :
        (auto ? sched.windowTotalSeconds > protection.max * 3600 : !canLock(end)) ?
        "This session exceeds your limit. Shorten it or increase the limit in Settings." : "";
    if (warning) return dialog("Before you start", note(warning),[back,["setup","Settings",()=>{
        guard.close(); openSettingsDialog();
    },true]]);
    const summary = auto ? `${formatScheduledDaysSummary(state.scheduledDays)} · ${sched.formattedStart} – ${sched.formattedEnd}. This repeats and may start immediately.` :
        `Ends ${new Date(end).toLocaleString([], {weekday:"short",hour:"numeric",minute:"2-digit"})} · ${getBlockedAppsCount()} selected apps`;
    const label = auto ? "Hold 3s to enable Auto" : "Hold 3s to start";
    dialog(auto ? "Schedule Hardcore Mode" : trial ? "2-minute trial" : "Start Hardcore Mode",
        `<span class="setting-label">${summary}</span>` +
        note("You can’t pause, edit the blocklist or use a cheat day. Closing the window keeps focus running in the tray.") +
        note(`Emergency unlock takes ${protection.delay} min. Your recovery key works immediately. You can also request 5 minutes in one app.`) +
        (isCheatDayToday() && !auto ? note("Starting now ends your cheat day.") : ""),
        [back,["hold",label,null,true]]);
    const hold = byId("hold");
    function cancel() { clearInterval(holdTimer); hold.textContent = label; }
    function begin() {
        cancel();
        const start = performance.now();
        holdTimer = setInterval(()=>{
            if (!guard.open || state.isFocusMode || !hold.isConnected) return cancel();
            const left = 3000 - (performance.now() - start);
            if (left > 0) { hold.textContent = `Keep holding · ${Math.ceil(left/1000)}s`; return; }
            cancel();
            guard.close();
            if (auto) {
                state.clockAutoEnabled = true;
                state.clockAutoDismissedWindowKey = null;
                renderFocusView();
                evaluateClockAutoSchedule();
            } else {
                if (isCheatDayToday()) endedCheat = getLocalDateKey();
                if (trial) {
                    state.focusModeType = "timer";
                    ensureClockWallTicker();
                }
                state.remainingSeconds = trial ? 120 : state.totalSeconds;
                trialPending = trial;
                state.clockTargetTimestamp = state.clockActiveWindowKey = null;
                state.clockIsAutoTriggered = false;
                state.isComplete = false;
                switchTab("focus");
                startTicker();
            }
        },50);
    }
    hold.onpointerdown = e => { if (e.button === 0) begin(); };
    hold.onpointerup = hold.onpointerleave = hold.onpointercancel = hold.onblur = cancel;
    hold.onkeydown = e => { if ([" ","Enter"].includes(e.key)) { e.preventDefault(); if (!e.repeat) begin(); } };
    hold.onkeyup = cancel;
}

function countMilestone(name) {
    const rec = milestones[getLocalDateKey()] ??= {};
    rec[name] = (rec[name] || 0) + 1;
}
function renderMilestones() {
    let card = byId("hardStats");
    if (!card) {
        card = document.createElement("article");
        card.className = "stats-kpi-card";
        card.id = "hardStats";
        document.querySelector(".stats-stage").append(card);
    }
    card.hidden = !protection.enabled && !Object.keys(milestones).length;
    if (card.hidden) return;
    const week = getWeekDates().map(date=>milestones[getLocalDateKey(date)]);
    card.innerHTML = `<span class="stats-kpi-label">Hardcore this week</span>` +
        Object.entries({completed:"Completed",resisted:"Distractions resisted",unlocked:"Early exits",passes:"App passes"})
            .map(([key,label])=>`<span class="setting-desc">${label} <strong>${week.reduce((n,r)=>n+(r?.[key]||0),0)}</strong></span>`).join("");
}

function clearLock(completed) {
    if (!lock) return;
    if (completed) countMilestone("completed");
    lock = null;
    if (guard.open) guard.close();
    send({type:"release"});
}
function unlock(usedKey) {
    if (!lock || Date.now() >= finishAt) return;
    if (usedKey) {
        protection.hash = null;
        state.clockAutoEnabled = false;
    }
    countMilestone("unlocked");
    if (state.focusModeType === "clock")
        state.clockAutoDismissedWindowKey = getClockScheduleState().windowKey;
    clearLock(false);
    clearClockSession();
    state.remainingSeconds = state.totalSeconds;
    renderSession();
    renderSettingsControls();
}

function emergency() {
    if (!lock) return;
    if (lock.request) return waiting();
    const apps = state.apps.filter(a => a.blocked);
    dialog("Emergency unlock",
        note("Keep focusing during the wait. You’ll have 60 seconds to confirm when it ends.") +
        (lock.pass ? note("One app is temporarily available. The rest stay blocked.") : !apps.length ? "" :
        `<div class="setting-group-block"><div class="field"><label for="passApp">Temporary access</label>
        <select id="passApp"></select></div>${note("Wait 1 minute, then use this app for up to 5 minutes.")}
        <button class="btn btn-secondary" id="requestPass">Request access</button></div>`) +
        `<button class="btn btn-secondary" id="requestExit">End session after ${lock.delay} min</button>
        <button class="btn btn-ghost" id="useKey">Use recovery key now</button>`,
        [["continueFocus","Continue focusing",()=>guard.close(),true]]);
    if (byId("passApp")) {
        for (const app of apps) byId("passApp").add(new Option(app.name,app.exe));
        byId("requestPass").onclick = ()=>requestUnlock(byId("passApp").value);
    }
    byId("requestExit").onclick = ()=>requestUnlock(null);
    byId("useKey").onclick = keyDialog;
}
function keyDialog() {
    dialog("Use recovery key",note("This ends the session immediately. You’ll need a new key before your next Hardcore session. Auto will turn off.") +
        `<div class="field"><label for="unlockCode">Recovery key</label><input id="unlockCode" type="password" autocomplete="off" maxlength="60">
        <span class="setting-desc" role="status" id="keyError"></span></div>`,
        [["keyBack","Back",emergency],["verify","End session",()=>{
            if (!lock || checkingKey) return;
            checkingKey = true;
            send({type:"digest",name:byId("unlockCode").value});
            byId("unlockCode").value = "";
        },true]]);
    byId("unlockCode").focus();
    byId("unlockCode").onkeydown = e=>{ if (e.key==="Enter") byId("verify").click(); };
}
function requestUnlock(exe) {
    if (!lock || lock.request || (exe && lock.pass)) return;
    lock.request = {exe, ready:Date.now() + (exe ? 1 : lock.delay)*60000};
    persistState();
    waiting();
}
function waiting() {
    const req = lock.request;
    const app = state.apps.find(a=>a.exe===req.exe);
    dialog(req.exe ? "Temporary access" : "End session early",
        `<span id="waitTime"></span><span class="setting-desc" id="waitNote"></span>
        <button id="useKey" class="btn btn-ghost">Use recovery key now</button>`,
        [["cancelWait","Cancel request",()=>{
            if (!lock?.request) return;
            countMilestone("resisted");
            lock.request = null;
            guard.close();
            renderSession();
        }],["confirmWait",app ? "Allow for 5 min" : "End session",()=>{
            const now = Date.now();
            if (lock?.request !== req || now < req.ready || now >= req.ready+60000 || now >= finishAt) return;
            if (!req.exe) return unlock(false);
            if (!app?.blocked || lock.pass) return;
            lock.pass = {exe:req.exe,until:Math.min(finishAt,now+300000)};
            lock.request = null;
            countMilestone("passes");
            guard.close();
            renderSession();
        },true]]);
    byId("useKey").onclick = keyDialog;
    updateWait();
}
function updateWait() {
    const now = Date.now();
    if (lock.pass && now >= lock.pass.until) lock.pass = null;
    const req = lock.request;
    if (!req) return;
    if (now >= req.ready + 60000) {
        lock.request = null;
        if (guard.open && byId("waitTime")) emergency();
        return;
    }
    if (!guard.open || !byId("waitTime")) return;
    const ready = now >= req.ready;
    const app = state.apps.find(a=>a.exe===req.exe);
    byId("waitTime").textContent = formatClock(Math.ceil((req.ready+(ready ? 60000 : 0)-now)/1000));
    byId("waitNote").textContent = (app ? app.name+" · " : "") + (ready ?
        "Confirm before the timer runs out." : "You can close this dialog. Reopen Emergency unlock to confirm.");
    byId("confirmWait").disabled = !ready;
}
let lastSettingsLock = null;
function renderProtection() {
    const active = !!lock;
    for (const section of [el.focusModeSwitch,el.timerSliderSection,el.clockScheduleSection])
        section.inert = active;
    if (lastSettingsLock !== state.isFocusMode) {
        lastSettingsLock = state.isFocusMode;
        if (el.settingsDialog.open) renderSettingsControls();
        el.strictLockBanner.querySelector("span").textContent = active ?
            "Hardcore Mode is active. Your app list is locked until this session ends." :
            "Strict Focus Lock is active. Finish or exit Focus Mode to change blocked apps.";
    }
    if (active) {
        updateWait();
        el.focusHeroLabel.textContent = lock.request ? "View unlock request" : "Emergency unlock";
        el.focusHeroIcon.innerHTML = '<rect x="5" y="10" width="14" height="11" rx="3"/><path d="M8 10V7a4 4 0 1 1 8 0v3"/>';
        el.focusSecondaryControls.hidden = true;
        el.btnExitFocus.hidden = el.btnResetTimer.hidden = el.btnUseCheatDay.hidden = true;
        if (lock.trial) el.clockCaption.textContent = "2 min trial";
        if (lock.pass) el.focusShieldText.textContent = "Temporary access";
        el.focusTitle.textContent = lock.trial ? "Hardcore trial" : "Hardcore Mode active";
        el.focusSubtitle.textContent = lock.pass ?
            `${state.apps.find(a=>a.exe===lock.pass.exe)?.name || "One app"} allowed for ${formatClock(Math.ceil((lock.pass.until-Date.now())/1000))}` :
            "Closing this window keeps focus running in the tray.";
    } else if (protection.enabled && !state.isFocusMode) {
        el.focusHeroLabel.textContent = "Start Hardcore Mode";
    }
    if (state.focusModeType === "clock" && state.clockStartTime === state.clockEndTime) {
        el.clockWindowDurationChip.textContent = "—";
        el.clockScheduleStatusText.textContent = "Choose different times";
        el.clockWindowSummaryNote.textContent = "Auto needs different start and stop times.";
    }
}
// Inert handles mouse and keyboard. Also guard synthetic activations and
// callbacks from controls that were already being dragged when Auto began.
for (const area of [el.focusModeSwitch,el.timerSliderSection,el.clockScheduleSection,
        el.btnUseCheatDay,el.btnResetTimer,el.btnEndCheatDayToday]) {
    for (const event of ["click","input","change","pointerdown","keydown"])
        area.addEventListener(event,e=>{ if(lock) { e.preventDefault(); e.stopImmediatePropagation(); } },true);
}

