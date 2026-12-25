"""Produce the embedded page from the original export. Never edit the handoff."""
from pathlib import Path
from base64 import b64encode

source = Path("121826NewUI/index.html").read_bytes()
markup, js = source.decode("utf-8").split("<script>", 1)
js = js.replace("\r\n", "\n")


def replace(old, new, count=1):
    global js
    if js.count(old) != count:
        raise ValueError(f"UI hook changed: {old}")
    js = js.replace(old, new)


def module(name):
    return Path("desktop", name).read_text(encoding="utf-8")


start = js.index("function loadPersisted()")
end = js.index("const TAB_ORDER", start)
js = js[:start] + "\n".join([module("bridge.js"), module("controls.js"), js[end:]])
js = js[:js.index("const saved = loadPersisted")] + js[js.index("const initialMinutes"):]
replace("apps: initialApps.length > 0 ? initialApps : DEFAULT_APPS.map((item) => ({ ...item })),", "apps: initialApps,")
replace("function renderFocusView() {", """function renderFocusView() {
          renderExportFocus();
          renderProtection();
          syncDesktop();
        }
        function renderExportFocus() {""")
replace("function persistState() {\n          savePersisted({", "function snapshot() {\n          return {")
replace("focusHistory: state.focusHistory\n          });", """focusHistory: state.focusHistory, endedCheat,
            protection, milestones
          };""")
replace("state.apps = DEFAULT_APPS.map((item) => ({ ...item }));", """state.apps = suggestions.map(item => ({ ...item, blocked: false }));
            resetProtection();
            endedCheat = null;""")
replace("if (existingGroups.length !== expectedCategories.length)", "if (!expectedCategories.length || existingGroups.length !== expectedCategories.length)")
replace('if (state.activeTab === nextTab) return;', '''if (nextTab === "selection") send({type:"scan"});
          if (state.activeTab === nextTab) return;''')
replace('function saveNewApp() {', 'function saveNewApp(executable) {\n          if (isSelectionLocked()) return;')
replace('el.errorAppName.hidden = true;\n\n          const newApp = {', '''el.errorAppName.hidden = true;
          if (typeof executable !== "string") {
            send({type:"resolve", name:nameVal});
            return;
          }
          const existing = state.apps.find(a => key(a.exe) === key(executable));
          if (existing) {
            existing.blocked = true;
            state.selectedCategory = "All";
            persistState();
            renderFocusView();
            renderSelectionView();
            closeAddAppDialog();
            pulseAppCard(existing.id);
            return;
          }
          const newApp = {
            exe: executable,''')
replace('state.focusModeType = nextMode;', """state.isFocusMode = false;
          state.remainingSeconds = state.totalSeconds;
          state.focusModeType = nextMode;""")
replace("return state.cheatDatesUsed.includes(getLocalDateKey(now));",
        "return endedCheat !== getLocalDateKey(now) && state.cheatDatesUsed.includes(getLocalDateKey(now));")
replace("state.cheatDatesUsed = state.cheatDatesUsed.filter((d) => d !== todayKey);",
        "endedCheat = todayKey;", 2)
replace("if (!state.cheatDatesUsed.includes(todayKey)) {", """endedCheat = null;
            if (!state.cheatDatesUsed.includes(todayKey)) {""")
replace("state.strictLock = !state.strictLock;", """if (isSelectionLocked() || protection.enabled) return;
          state.strictLock = !state.strictLock;""")
replace('el.btnSettingChime.setAttribute("aria-checked", String(state.soundEnabled));',
        '''el.btnSettingStrictLock.disabled = protection.enabled || isSelectionLocked();
          el.btnPromptResetDefaults.disabled = el.btnConfirmResetDefaults.disabled = isSelectionLocked();
          el.btnSettingChime.setAttribute("aria-checked", String(state.soundEnabled));''')
replace('function resetToDefaults() {','function resetToDefaults() {\n          if (isSelectionLocked()) return;')
replace('const ctx = new AudioCtx();','const ctx = new AudioCtx();\n            setTimeout(() => ctx.close(), 2500);')
# Preserve handoff rendering and use one desktop clock for active sessions.
def section(start, end, code):
    global js
    a = js.index(start)
    b = js.index(end, a)
    js = js[:a] + code + "\n" + js[b:]


section("function stopTicker()", "function completeFocusSession()", "")
section("function startTicker()", "function setDurationMinutes", "")
section("function commitFocusProgress", "function getEffectiveDayRecord", module("schedule.js"))
replace("buildClockTicks();\n        ensureClockWallTicker();",
        module("protection.js") + "\n        buildClockTicks();\n        restoreDesktop();\n        ensureClockWallTicker();")
replace("return state.strictLock && state.isFocusMode;", "return !!lock || (state.strictLock && state.isFocusMode);")
replace("function renderSettingsControls() {", "function renderSettingsControls() {\n          renderProtectionSettings();")
replace("renderMonthlyCalendar(todayKey);", "renderMonthlyCalendar(todayKey);\n          renderMilestones();")
replace('el.btnSettingStrictLock.setAttribute("aria-checked", String(state.strictLock));',
        'el.btnSettingStrictLock.setAttribute("aria-checked", String(protection.enabled || state.strictLock));')
replace("state.lastTickAt = null;\n          state.lastCommitAt = null;", """state.lastTickAt = null;
          state.lastCommitAt = null;
          state.isRunning = false;
          state.unsavedFocusSeconds = 0;
          clearLock(true);""")
replace('state.clockCompletedWindowKey = state.clockActiveWindowKey;\n            persistState();',
        'state.clockCompletedWindowKey = state.clockActiveWindowKey;')
replace("if (prefersReducedMotion()) {\n            applyStateFn();", "if (document.hidden || prefersReducedMotion()) {\n            applyStateFn();")
replace('function setDurationMinutes(minutes, options = { keepRunning: false }) {',
        'function setDurationMinutes(minutes, options = { keepRunning: false }) {\n          if (lock) return;')
replace('if (!state.clockAutoEnabled) return;', 'if (!state.clockAutoEnabled || state.isFocusMode || activeTlHandle || guard.open) return;')
replace('if (!sched.isActiveNow || !sched.windowKey || !sched.windowEnd) return;',
        '''if (!sched.isActiveNow || !sched.windowKey || !sched.windowEnd || sched.isFullDay ||
              isCheatDayToday(sched.windowStart)) return;''')
replace('const beginScheduledFocus = () => {', '''const beginScheduledFocus = () => {
            if (!state.clockAutoEnabled || state.isFocusMode || state.focusModeType !== "clock" ||
                sched.windowKey !== getClockScheduleState().windowKey) return;''')
replace('state.clockAutoEnabled = !state.clockAutoEnabled;', '''if (lock) return;
          if (!state.clockAutoEnabled && protection.enabled) return confirmHardcore(true);
          state.clockAutoEnabled = !state.clockAutoEnabled;
          if (!state.clockAutoEnabled && state.clockIsAutoTriggered) clearClockSession();''')
replace('Boolean(saved.clockAutoEnabled) : true,', 'Boolean(saved.clockAutoEnabled) : (saved.scheduleArmed ?? true),')
replace('state.clockStartTime = validStart;', '''if (lock) return;
          scheduleEdited();
          state.clockStartTime = validStart;''')
replace('const info = getClockTargetInfo(new Date());\n              state.clockActiveWindowKey = null;',
        'const info = {targetDate:new Date(manualClockEnd())};\n              info.remainingSeconds = (info.targetDate - Date.now()) / 1000;\n              state.clockActiveWindowKey = null;')
replace('persistState();\n          renderFocusView();\n          if (opts.reevaluate', 
        'if (state.isRunning) finishAt = state.clockTargetTimestamp;\n          persistState();\n          renderFocusView();\n          if (opts.reevaluate')
replace("state.clockAutoDismissedWindowKey = null;\n          persistState();\n          renderFocusView();\n          evaluateClockAutoSchedule();",
        "scheduleEdited();\n          persistState();\n          renderFocusView();\n          evaluateClockAutoSchedule();", 2)
for side in ("Start", "End"):
    field = f"el.inputClock{side}Time"
    replace(f"{field}.value = state.clock{side}Time;", f"if (document.activeElement !== {field}) {field}.value = state.clock{side}Time;")
replace('el.btnFocusMode.addEventListener("click", () => {', '''el.btnFocusMode.addEventListener("click", () => {
          if (lock) return emergency();
          if (protection.enabled) return confirmHardcore(false);''')
replace("const exitWork = () => {", """if (lock) return emergency();
          const exitWork = () => {
            if (lock) return;""")
replace("const applyCheatDay = () => {", "const applyCheatDay = () => {\n            if (lock) return;")
replace('flushUnsavedFocusTime(false);', 'flushUnsavedFocusTime(false); persistState();', 2)


replace("evaluateClockAutoSchedule({ silent: true });\n        }", """evaluateClockAutoSchedule({ silent: true });
        }
        send({type:"ready"});""")
# Keep the handoff intact and swap only its brand mark in both build variants.
a = markup.index('<svg class="brand-mark"')
b = markup.index('</svg>',a) + len('</svg>')
encoded = b64encode(Path('LockTFIn.png').read_bytes()).decode("ascii")
logo = f'<img class="brand-mark" width="28" height="28" alt="" src="data:image/png;base64,{encoded}">'
markup = markup[:a] + logo + markup[b:]
Path('bin/reference.html').write_bytes((markup + '<script>' + source.decode("utf-8").split('<script>',1)[1]).encode('utf-8'))
output = (markup + "<script>" + js).encode("utf-8")
Path("bin/desktop.html").write_bytes(output)

