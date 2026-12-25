// The export owns the timeline, weekdays and schedule calculations. This layer
// keeps a fixed deadline and accounts for time across sleep, tray and restart.
let finishAt = 0, creditedThrough = 0;
function deadline() {
    return state.isRunning ? finishAt : 0;
}

function persistState() {
    const session = state.isFocusMode ? {
        running: state.isRunning, target: state.clockTargetTimestamp,
        total: state.clockSessionTotalSeconds, auto: state.clockIsAutoTriggered,
        windowKey: state.clockActiveWindowKey, creditedThrough,
        remaining: state.isRunning ? null : state.remainingSeconds,
        end: deadline(), lock
    } : null;
    const json = JSON.stringify({...snapshot(), session});
    if (lastSaved !== json) {
        lastSaved = json;
        send({type:"save", json});
    }
}

function syncDesktop() {
    const config = JSON.stringify({type:"session", until:deadline(), hard:!!lock,
        exception:lock?.pass?.exe, expires:lock?.pass?.until || 0,
        enabled:state.apps.filter(app => app.blocked).map(app => app.exe)});
    if (config !== previous) {
        previous = config;
        send(JSON.parse(config));
    }
    persistState();
}

function flushUnsavedFocusTime(completed = false) {
    if (!state.isRunning || !creditedThrough) return;
    const end = Math.min(Date.now(), finishAt);
    while (creditedThrough < end) {
        const date = new Date(creditedThrough);
        const boundary = addLocalDays(date, 1).getTime();
        const next = Math.min(end, boundary);
        const seconds = Math.floor((next - creditedThrough) / 1000);
        if (seconds) {
            const rec = state.focusHistory[getLocalDateKey(date)] ??= {seconds:0, sessions:0};
            rec.seconds += seconds;
            creditedThrough += seconds * 1000;
        }
        if (next !== boundary) break;
        creditedThrough = boundary;
    }
    if (completed) {
        const rec = state.focusHistory[getLocalDateKey(new Date(end))] ??= {seconds:0, sessions:0};
        rec.sessions++;
    }
    state.unsavedFocusSeconds = Math.max(0, (end - creditedThrough) / 1000);
    state.lastCommitAt = Date.now();
}

function stopTicker() {
    flushUnsavedFocusTime();
    clearInterval(state.tickHandle);
    state.tickHandle = null;
    state.unsavedFocusSeconds = 0;
    creditedThrough = 0;
}

function renderSession() {
    renderFocusView();
    if (state.activeTab === "selection") renderSelectionView();
    if (state.activeTab === "stats") renderStatsView();
}

function pulse() {
    if (!state.isRunning || !state.tickHandle) return;
    const now = Date.now();
    if (now >= finishAt) {
        completeFocusSession();
        return;
    }
    if (state.focusModeType === "timer") state.remainingSeconds = (finishAt - now) / 1000;
    state.unsavedFocusSeconds = Math.max(0, (now - creditedThrough) / 1000);
    if (now - state.lastCommitAt >= 5000 || new Date(creditedThrough).getDate() !== new Date(now).getDate())
        flushUnsavedFocusTime();
    renderSession();
}

function manualClockEnd() {
    const now = new Date();
    const end = parseMinutesOfDay(state.clockEndTime);
    const target = new Date(now.getFullYear(), now.getMonth(), now.getDate(), Math.floor(end/60), end%60);
    if (target <= now) target.setDate(target.getDate() + 1);
    return target.getTime();
}

function startTicker(resume = null) {
    if (state.isRunning) return;
    const now = Date.now();
    if (state.focusModeType === "clock") {
        const sched = getClockScheduleState();
        if (!(state.clockTargetTimestamp > now)) {
            state.clockTargetTimestamp = manualClockEnd();
            state.clockActiveWindowKey = sched.windowKey;
            state.clockSessionTotalSeconds = Math.ceil((state.clockTargetTimestamp - now) / 1000);
        }
        finishAt = state.clockTargetTimestamp;
    } else finishAt = resume?.end || Math.round(now + state.remainingSeconds * 1000);
    if (!resume && protection.enabled) {
        if (!canLock(finishAt)) return;
        lock = {delay:protection.delay, trial:trialPending};
        trialPending = false;
    }
    state.isRunning = state.isFocusMode = true;
    state.isComplete = false;
    creditedThrough = resume?.creditedThrough > 0 && resume.creditedThrough <= now &&
        now - resume.creditedThrough < 26 * 3600000 ? resume.creditedThrough : now;
    state.lastCommitAt = now;
    state.tickHandle = setInterval(pulse, 250);
    pulse();
}

function clearClockSession() {
    stopTicker();
    state.isFocusMode = state.isRunning = state.isComplete = state.clockIsAutoTriggered = false;
    state.clockActiveWindowKey = state.clockTargetTimestamp = null;
    state.clockSessionTotalSeconds = 0;
}

function scheduleEdited() {
    if (protection.enabled) state.clockAutoEnabled = false;
    if (state.isFocusMode && state.clockIsAutoTriggered) clearClockSession();
    state.clockAutoDismissedWindowKey = state.clockCompletedWindowKey = null;
}

function checkCalendar() {
    const today = getLocalDateKey();
    if (today !== day) {
        day = today;
        renderSettingsControls();
        renderSession();
    }
    if (state.isRunning) {
        pulse();
    } else if (state.focusModeType === "clock") {
        if (state.isFocusMode && state.clockTargetTimestamp <= Date.now()) {
            clearClockSession();
            renderSession();
        }
        evaluateClockAutoSchedule({silent:document.hidden});
    }
}

function restoreDesktop() {
    window.chrome.webview.addEventListener("message", ({data}) => {
        if (data.type === "frame") syncWindow(data);
        if (data.type === "found") applySuggestions(data.apps);
        if (data.type === "resolved" && el.addAppDialog.open && data.exe) saveNewApp(data.exe);
        if (data.type === "wake") checkCalendar();
        receiveProtection(data);
    });
    const s = saved.session;
    const clock = state.focusModeType === "clock";
    const sched = getClockScheduleState();
    if (saved.skippedStart && sched.windowKey?.startsWith(saved.skippedStart+"|"))
        state.clockAutoDismissedWindowKey = sched.windowKey;
    if (s && (!isCheatDayToday() || s.lock)) {
        const remaining = s.running ? (s.end - Date.now()) / 1000 : s.remaining;
        if (clock ? s.target > Date.now() && s.target <= Date.now()+26*3600000 : remaining > 0 && remaining <= 26*3600) {
            state.isFocusMode = true;
            if (clock) {
                state.clockActiveWindowKey = s.windowKey || sched.windowKey;
                state.clockIsAutoTriggered = s.auto ?? !!s.activeStart;
                state.clockTargetTimestamp = s.target;
                state.clockSessionTotalSeconds = s.total;
            } else state.remainingSeconds = Math.min(remaining, state.totalSeconds);
            if (s.running) {
                lock = s.lock || null;
                startTicker(s);
            }
        } else if (s.running && s.end > 0 && s.end <= Date.now()) {
            state.isComplete = true;
            if (!clock) state.remainingSeconds = 0;
            if (s.windowKey) state.clockCompletedWindowKey = s.windowKey;
            if (s.creditedThrough > 0 && s.end - s.creditedThrough <= 26 * 3600000) {
                finishAt = s.end;
                creditedThrough = s.creditedThrough;
                state.isRunning = true;
                flushUnsavedFocusTime(true);
                state.isRunning = false;
                state.unsavedFocusSeconds = 0;
                if (s.lock) countMilestone("completed");
            }
        }
    }
    send({type:"scan"});
}
