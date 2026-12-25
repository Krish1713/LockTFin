#if TEST
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using System.Runtime.InteropServices;

namespace FocusMode
{
    internal partial class Desktop
    {
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        static void Check(bool ok, string description)
        {
            if (!ok) throw new Exception("FAILED " + description);
            Console.WriteLine("PASS " + description);
        }
        async Task Script(string code)
        {
            var response = await Web.ExecuteScriptAsync("(()=>{try{"+code+";return true}catch(e){return e.stack}})()");
            if (response != "true") throw new Exception(code+" returned "+response);
            await Task.Delay(70);
        }
        async Task Expect(string expression, string label)
        {
            Check(await Web.ExecuteScriptAsync("Boolean(" + expression + ")") == "true", label);
        }
        async Task LoadPage(string page)
        {
            var ready = new TaskCompletionSource<bool>();
            EventHandler<CoreWebView2NavigationCompletedEventArgs> handler = (s, args) => ready.TrySetResult(args.IsSuccess);
            Web.NavigationCompleted += handler;
            OpenPage(page);
            if (await Task.WhenAny(ready.Task, Task.Delay(5000)) != ready.Task || !ready.Task.Result)
                throw new Exception("Navigation failed");
            Web.NavigationCompleted -= handler;
            await Task.Delay(250);
            await Script(@"window.id = k=>document.getElementById(k);
                window.click=k=>id(k).click(); window.q=s=>document.querySelector(s)");
        }
        async Task RunTests()
        {
            if (File.Exists(file)) File.Delete(file);
            await Web.AddScriptToExecuteOnDocumentCreatedAsync(
                "window.errs=[];window.addEventListener('error',e=>errs.push(e.message));");
            await Web.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia",
                "{\"features\":[{\"name\":\"prefers-reduced-motion\",\"value\":\"reduce\"}]}");
            await LoadPage(Page());
            Console.WriteLine("Browser errors " + await Web.ExecuteScriptAsync("errs"));
            for (int i=0;i<50 && scanning;i++) await Task.Delay(100);
            Check(File.Exists(file), "preferences saved");
            await Expect("!q('.is-blocked') && id('focusShieldText').textContent.includes('No apps')", "fresh scan opts into nothing");
            await WindowTests();
            await Script("click('tabBtnSelection')");
            await Task.Delay(350);
            await Expect("getComputedStyle(document.body).scrollbarWidth==='none' && innerWidth===document.documentElement.clientWidth", "selection scrollbar hidden");
            if (await Web.ExecuteScriptAsync("!!q('.app-card')") == "true")
            {
                await Script("q('[data-bulk=block-all]').click()");
                await Expect("q('.app-card.is-blocked')", "category block all");
                await Script("q('[data-bulk=clear-all]').click()");
                await Expect("!q('.app-card.is-blocked')", "category clear");
            }
            await Script("click('btnOpenAddAppModal');id('inputAppName').value='WindowFixture.exe';id('inputAppDetail').value='Sample';click('btnSaveApp')");
            await Task.Delay(200);
            await Expect("q('.app-card.is-blocked .app-name')?.textContent==='WindowFixture.exe'", "add and block");
            await Script("click('btnDockReturnFocus');q('[data-minutes=\"15\"]').click(); click('btnOpenSettings');click('btnSettingStrictLock');click('btnSettingChime');click('btnDoneSettings')");
            await LoadPage(Page());
            await Expect("id('timerClock').textContent==='15:00' && q('.app-card.is-blocked') && id('btnSettingChime').ariaChecked==='false'","reopen selections and preferences");

            var existing = Process.Start(Path.GetFullPath("bin/check/WindowFixture.exe"));
            try
            {
                existing.WaitForInputIdle(3000);
                await Task.Delay(220);
                existing.Refresh();
                IntPtr h = existing.MainWindowHandle;
                Check(h != IntPtr.Zero && !IsIconic(h), "idle leaves fixture alone");
                await Script("click('btnFocusMode')");
                await Task.Delay(350);
                Check(session.Active && IsIconic(h), "existing window minimized by session");
                var display = await Web.ExecuteScriptAsync("id('timerClock').textContent");
                await MinimizeAndRestore(1400);
                await Task.Delay(450);
                Check(session.Active && display != await Web.ExecuteScriptAsync("id('timerClock').textContent"),
                    "session and timer continue while minimized");
                var launched = Process.Start(Path.GetFullPath("bin/check/WindowFixture.exe"));
                for (int i=0;i<45 && !launched.HasExited;i++) await Task.Delay(100);
                Check(launched.HasExited && launched.ExitCode == 0, "new launch closed gracefully");
                await Script("click('tabBtnSelection')");
                await Task.Delay(250);
                await Expect("!id('strictLockBanner').hidden && q('.block-switch-btn').disabled","strict lock");
                await Script("click('btnBannerReturnFocus');click('btnFocusMode')");
                Check(!session.Active, "pause releases apps");
                await Script("click('btnResetTimer');click('btnFocusMode')");
                Check(session.Active, "reset and resume");
                await Script("click('btnUseCheatDay')");
                Check(!session.Active, "cheat day releases apps");
                await Expect("!id('cheatDayBanner').hidden && id('cheatAllowanceText').textContent.startsWith('1 of 2')","cheat allowance");
                await Script(@"click('btnEndCheatDayToday');click('btnModeClock');q('[data-day-preset=everyday]').click();
                    const earlier = new Date(Date.now()-300000);
                    id('inputClockStartTime').value = [earlier.getHours(),earlier.getMinutes()].map(n=>String(n).padStart(2,'0')).join(':');
                    id('inputClockStartTime').dispatchEvent(new Event('change'));const later = new Date(Date.now()+600000);
                    id('inputClockEndTime').value = [later.getHours(),later.getMinutes()].map(n=>String(n).padStart(2,'0')).join(':');
                    id('inputClockEndTime').dispatchEvent(new Event('change'))");
                Check(session.Active, "clock schedule starts native blocking without a button press");
                await Expect("document.querySelectorAll('.day-pill[aria-pressed=true]').length===7", "weekday selection");
                await Script("click('btnExitFocus');click('btnOpenSettings');click('btnPromptResetDefaults');click('btnConfirmResetDefaults');click('btnDoneSettings')");
                Check(!session.Active, "exit releases apps");
                await Expect("!q('.is-blocked') && id('timerClock').textContent==='25:00' && !q('.card-delete-btn')","restore defaults clears custom apps");
                await Script("click('btnFocusMode');let real=Date.now;Date.now=()=>real()+1600000");
                await Task.Delay(650);
                Check(!session.Active, "expiration");
                await Expect("id('focusTitle').textContent==='Session complete' && errs.length===0", "completion view without script errors");
            }
            finally { if(!existing.HasExited) PostMessage(existing.MainWindowHandle,16,IntPtr.Zero,IntPtr.Zero); }
            await CalendarAndMotion();
            await HardcoreTests();
            if (Environment.GetEnvironmentVariable("FOCUS_COMPARE") == "1") await Compare();
        }

        async Task WindowTests()
        {
            Check(ClientRectangle.Size == Size && PointToScreen(Point.Empty) == Location,
                "client fills the window without a title bar");
            var before = Bounds;
            Size = new Size(720, 490);
            await Task.Delay(180);
            await Expect("innerWidth === document.documentElement.clientWidth && getComputedStyle(document.documentElement).scrollbarWidth==='none'",
                "no scrollbar or reserved scrollbar gutter");
            await Script("window.scrollTo({top:150,behavior:'instant'})");
            await Expect("scrollY > 0", "content remains scrollable");
            await Script("window.scrollTo({top:0,behavior:'instant'}); click('btnOpenSettings')");
            await Expect("getComputedStyle(q('.modal-body')).scrollbarWidth==='none'", "dialog scrollbars hidden");
            await Script("click('btnDoneSettings')");
            var small = Bounds;
            const string toggle = "q('.header-inner').dispatchEvent(new MouseEvent('dblclick',{bubbles:true}))";
            await Script(toggle);
            await Task.Delay(300);
            Check(WindowState == System.Windows.Forms.FormWindowState.Maximized &&
                Bounds == System.Windows.Forms.Screen.FromControl(this).WorkingArea, "maximize respects the taskbar");
            await Script(toggle);
            await Task.Delay(250);
            Check(WindowState == System.Windows.Forms.FormWindowState.Normal && Bounds == small,
                "double-click restores windowed size");
            Bounds = before;
            await CheckControls("regular", "rgb(20, 20, 19)");
            await MinimizeAndRestore(250);
            await MinimizeAndRestore(250);
            await Script("q('[data-window=fullscreen]').click()");
            await Task.Delay(350);
            Check(fullscreen && Bounds == System.Windows.Forms.Screen.FromControl(this).Bounds, "fullscreen fills the monitor");
            await Expect("q('[data-window=fullscreen]').title.includes('Exit')", "fullscreen exit icon state");
            await MinimizeAndRestore(250);
            await Script("window.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))");
            await Task.Delay(300);
            Check(!fullscreen && Bounds == before, "Escape restores the original window");
            await Script(toggle);
            await Task.Delay(300);
            await Script("q('[data-window=fullscreen]').click()");
            await Task.Delay(300);
            await Script("q('[data-window=fullscreen]').click()");
            await Task.Delay(300);
            Check(!fullscreen && Bounds == System.Windows.Forms.Screen.FromControl(this).WorkingArea,
                "fullscreen returns to maximized window");
            await Script(toggle);
            bool closing = false;
            System.Windows.Forms.FormClosingEventHandler cancel = (sender, args) => {closing=true;args.Cancel=true;};
            FormClosing += cancel;
            await Script("q('[data-window=close]').click()");
            FormClosing -= cancel;
            Check(closing, "close control requests a normal close");
        }

        async Task MinimizeAndRestore(int delay)
        {
            var previousState = WindowState;
            var previousBounds = Bounds;
            await Script("q('[data-window=minimize]').click()");
            await Task.Delay(delay);
            Check(IsIconic(Handle) && !browser.IsVisible, "minimize hides WebView");
            SendMessage(Handle, WM_SYSCOMMAND, (IntPtr)SC_RESTORE, IntPtr.Zero);
            await Task.Delay(380);
            Check(WindowState == previousState && browser.IsVisible && browser.Bounds == ClientRectangle,
                "restore returns a visible, correctly sized WebView");
            Check(Bounds == previousBounds, "minimize and restore preserve window dimensions");
            await Expect("errs.length===0 && !!q('.app-header')", "restored page responds");
        }

        async Task CheckControls(string theme, string color)
        {
            await Script("document.dispatchEvent(new PointerEvent('pointermove',{clientX:innerWidth-10,clientY:15}))");
            // Hidden windows may defer the first paint beyond the CSS transition.
            for (int i=0; i<20 && await Web.ExecuteScriptAsync("getComputedStyle(q('.window-controls')).opacity==='1'")!="true"; i++)
                await Task.Delay(75);
            await Expect("getComputedStyle(q('.window-controls')).opacity==='1' && getComputedStyle(q('[data-window=minimize]')).color==='" + color + "'",
                theme + " hover controls visible with matching contrast");
            await Expect("Array.from(document.querySelectorAll('[data-window]')).every(b=>{const r=b.getBoundingClientRect();return document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)===b})",
                theme + " controls are clickable");
            using (var stream = File.Create("bin/check/controls-"+theme+".png"))
                await Web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
            await Script("document.dispatchEvent(new PointerEvent('pointermove',{clientX:100,clientY:200}))");
            await Task.Delay(500);
            await Expect("getComputedStyle(q('.window-controls')).opacity==='0'", theme + " controls disappear on pointer exit");
        }

        async Task CalendarAndMotion()
        {
            // Fixed local dates exercise recurrence without changing the Windows clock.
            var monday = @"<script>
                const RealDate=Date;
                window.fakeTime = new RealDate(2026,11,14,8,0,0).getTime();
                window.Date=class extends RealDate {
                    constructor(...parts){if(parts.length)super(...parts);else super(window.fakeTime)}
                    static now(){return window.fakeTime}
                };
                window.tones=0;
                const Audio=window.AudioContext;
                window.AudioContext=class extends Audio {
                    createOscillator(){window.tones++;return super.createOscillator()}
                };</script><script>";
            await LoadPage(Page().Replace("<script>", monday));
            await Script("click('btnModeClock');q('[data-day-preset=weekdays]').click();q('[data-clock-start=\"09:00\"]').click()");
            await Expect("!id('focusCard').classList.contains('is-running') && id('btnClockAutoToggle').getAttribute('aria-checked')==='true'", "armed before start");
            await Script("window.scrollTo({top:document.body.scrollHeight,behavior:'instant'})");
            using (var output = File.Create("bin/check/schedule.png"))
                await Web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, output);
            await Script("window.fakeTime+=3600000");
            await Script("q('[data-window=minimize]').click()");
            await Task.Delay(2300);
            Check(IsIconic(Handle) && File.ReadAllText(file).Contains("\"windowKey\":\"2026-12-14|09:00|17:00\""),
                "scheduled start while minimized");
            SendMessage(Handle, WM_SYSCOMMAND, (IntPtr)SC_RESTORE, IntPtr.Zero);
            await Task.Delay(400);
            await Expect("id('timerClock').textContent==='8:00:00' && id('focusCard').classList.contains('is-running')", "automatic 9 AM start");
            await Script("window.fakeTime+=8*3600000");
            await Task.Delay(550);
            await Expect("id('focusCard').classList.contains('is-complete') && tones===3","clock completes with three chime notes");
            await Script("window.fakeTime=new RealDate(2026,11,19,8).getTime()");
            await Task.Delay(1200);
            await Expect("!id('focusCard').classList.contains('is-running')","weekend skipped by weekday schedule");
            await Script("window.fakeTime=new RealDate(2026,11,21,10).getTime()");
            await Task.Delay(1200);
            await Expect("id('focusCard').classList.contains('is-running')","next selected day restarts clock");
            await Script("click('btnUseCheatDay');click('btnOpenSettings');id('selectCheatPeriod').value='month';id('selectCheatPeriod').dispatchEvent(new Event('change'));click('btnDoneSettings')");
            await Expect("id('cheatAllowanceText').textContent.includes('this month') && !id('cheatDayBanner').hidden","monthly allowance");
            await Script("window.fakeTime=new RealDate(2027,0,1,8).getTime()");
            // The native calendar wake runs every two seconds. Wait for that
            // update rather than sampling midway through the first interval.
            const string reset = "id('cheatDayBanner').hidden && id('cheatAllowanceText').textContent.startsWith('2 of 2')";
            for (int i=0; i<40 && await Web.ExecuteScriptAsync(reset)!="true"; i++) await Task.Delay(100);
            await Expect(reset,"calendar reset at month boundary");
            await Script(@"window.setClock=(which,value)=>{let field=id('inputClock'+which+'Time');field.value=value;field.dispatchEvent(new Event('change'))};
                setClock('Start','22:15');setClock('End','02:30');window.fakeTime=new RealDate(2027,0,1,22,14,59).getTime()");
            await Task.Delay(1200);
            await Expect("!id('focusCard').classList.contains('is-running')", "overnight schedule waits until exact minute");
            await Script("window.fakeTime+=1000");
            await Task.Delay(1200);
            await Expect("id('timerClock').textContent==='4:15:00'", "Friday overnight start");
            await Script("window.fakeTime=new RealDate(2027,0,2,1).getTime()");
            await Task.Delay(1200);
            await Expect("id('timerClock').textContent==='1:30:00' && id('focusCard').classList.contains('is-running')", "Friday session continues into unselected Saturday");
            var saturday=monday.Replace("2026,11,14,8,0,0","2027,0,2,1,0,0");
            await LoadPage(Page().Replace("<script>", saturday));
            await Expect("id('inputClockStartTime').value==='22:15' && id('inputClockEndTime').value==='02:30' && id('timerClock').textContent==='1:30:00'", "reopen restores schedule and remaining time");
            await Script("click('btnExitFocus')");
            await Task.Delay(1200);
            await Expect("!id('focusCard').classList.contains('is-running') && id('btnClockAutoToggle').getAttribute('aria-checked')==='true'", "exit skips only this occurrence");
            await Script("window.fakeTime=new RealDate(2027,0,4,23).getTime()");
            await Task.Delay(1200);
            await Expect("id('focusCard').classList.contains('is-running')","next weekday starts automatically after exit");
            await Script("click('btnClockAutoToggle')");
            await Expect("!id('focusCard').classList.contains('is-running')", "switch disables automatic blocking");
            await Script("click('btnClockAutoToggle');id('inputClockEndTime').value='22:15';id('inputClockEndTime').dispatchEvent(new Event('change'))");
            await Expect("!id('focusCard').classList.contains('is-running') && id('clockScheduleStatusText').textContent.includes('different')","identical times do not block");
            await Script(@"for (const name of ['Start','End','End','End','End']) {
                const big = name==='End' && ['22:15','23:15','00:15','01:15'].includes(id('inputClockEndTime').value);
                if (name==='End' && !big) break;
                id('clockTl'+name+'Handle').dispatchEvent(new KeyboardEvent('keydown',{key:big?'ArrowRight':'ArrowLeft',shiftKey:big}));
            }");
            await Expect("id('inputClockStartTime').value==='22:00' && id('inputClockEndTime').value==='02:15' && id('focusCard').classList.contains('is-running')", "both sliders apply overnight times");
            await Script("id('inputClockStartTime').value='23:30';id('inputClockStartTime').dispatchEvent(new Event('change'))");
            await Expect("!id('focusCard').classList.contains('is-running')", "moving start into the future releases apps");
            await Script("click('btnExitFocus');click('btnModeTimer')");
            await Web.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia","{\"features\":[]}");
            await LoadPage(Page());
            await Script("click('btnFocusMode')");
            await Task.Delay(1200);
            await Expect("document.body.classList.contains('is-focus-mode')","animated focus entry");
            await CheckControls("focus", "rgb(250, 249, 245)");
            await Expect("q('.brand-mark').naturalWidth===512 && getComputedStyle(q('.brand-mark')).backgroundColor==='rgb(250, 249, 245)'","teal padlock on contrasting active header");
            await Expect("getComputedStyle(document.documentElement).scrollbarWidth==='none' && innerWidth===document.documentElement.clientWidth", "active focus has no scrollbar");
            using (var output = File.Create("bin/check/active.png"))
                await Web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, output);
            await Script("click('btnExitFocus')");
            await Task.Delay(1200);
            await Expect("!document.body.classList.contains('is-focus-mode') && errs.length===0","animated focus exit");
            await Script(@"window.pieces=0;
                const context=id('confettiCanvas').getContext('2d');
                const paint=context.fillRect.bind(context);
                context.fillRect=(...args)=>{pieces++;paint(...args)};
                click('btnFocusMode')");
            await Task.Delay(1100);
            await Script("window.realNow=Date.now;Date.now=()=>realNow()+6000000");
            await Task.Delay(2000);
            await Expect("pieces>0 && errs.length===0","confetti painted on completion");
            await Web.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia",
                "{\"features\":[{\"name\":\"prefers-reduced-motion\",\"value\":\"reduce\"}]}");
        }

        async Task HardcoreTests()
        {
            File.Delete(file);
            await LoadPage(Page());
            await Script(@"click('tabBtnSelection');click('btnOpenAddAppModal');id('inputAppName').value='WindowFixture.exe';click('btnSaveApp')");
            await Task.Delay(300);
            await Script("click('tabBtnFocus');click('btnOpenSettings');click('hardMode');click('createKey')");
            await Task.Delay(200);
            await Expect("!!id('code') && id('code').textContent.length===29", "one-time key shown");
            var code = await Web.ExecuteScriptAsync("id('code').textContent");
            await Script("click('saveKey');click('btnDoneSettings')");
            Check(!File.ReadAllText(file).Contains(code.Trim('\"')), "no recovery plaintext in preferences");
            await Script("click('btnFocusMode');id('hold').dispatchEvent(new KeyboardEvent('keydown',{key:' '}))");
            await Task.Delay(3300);
            Check(engine.hard && session.Active, "hardcore activates after hold");
            await Script(@"click('btnResetTimer');click('btnModeClock');click('btnUseCheatDay');click('btnOpenSettings')");
            await Expect(@"id('hardMode').disabled && id('btnSettingStrictLock').disabled && id('btnPromptResetDefaults').disabled &&
                id('btnModeTimer').getAttribute('aria-pressed')==='true' && id('focusCard').classList.contains('is-running')",
                "hardcore locks settings, mode, reset and cheat day");
            using (var output = File.Create("bin/check/hard-settings.png"))
                await Web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, output);
            await Script("click('btnDoneSettings');q('[data-window=close]').click()");
            await Task.Delay(300);
            Check(!Visible && tray.Visible && session.Active, "closing keeps blocking in tray");
            Reveal(true);
            await Task.Delay(250);
            using (var output = File.Create("bin/check/emergency.png"))
                await Web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, output);
            await Script("click('requestExit')");
            await Expect("id('confirmWait').disabled && id('waitTime').textContent.startsWith('0')", "early confirmation disabled");
            await LoadPage(Page());
            await Script("click('btnFocusMode')");
            await Expect("id('confirmWait').disabled && id('guard').open", "restore active lock and pending request");
            await Script("click('cancelWait');click('tabBtnStats')");
            await Expect("id('hardStats').innerText.includes('Distractions resisted 1') || id('hardStats').textContent.includes('Distractions resisted 1')", "canceled request counted");
            await Script("click('tabBtnFocus');click('btnFocusMode');click('requestPass');window.originalNow=Date.now;Date.now=()=>originalNow()+61000");
            await Task.Delay(400);
            await Script("click('confirmWait')");
            Check(engine.Running && !session.Active, "timed pass exempts only selected fixture");
            await Script("Date.now=()=>originalNow()+362000");
            await Task.Delay(450);
            Check(session.Active, "timed pass expires");
            await Script("click('btnFocusMode');click('useKey');id('unlockCode').value='wrong';click('verify')");
            await Expect("id('keyError').textContent.length>0", "invalid recovery key rejected");
            await Script("id('unlockCode').value="+code+";click('verify')");
            Check(!engine.Running && !session.Active, "key immediately releases session");
            await LoadPage(Page());
            await Script("click('btnFocusMode')");
            await Expect("!!id('setup') && !id('hold') && !errs.length","new key required before another lock");
            await Script("click('setup');click('createKey')");
            await Task.Delay(200);
            await Script("click('saveKey');click('btnDoneSettings');click('btnFocusMode');id('hold').dispatchEvent(new KeyboardEvent('keydown',{key:' '}))");
            await Task.Delay(3300);
            await Script("click('btnFocusMode');click('requestExit');window.realNow=Date.now;Date.now=()=>realNow()+361000");
            await Task.Delay(450);
            await Expect("!!id('requestExit') && !id('confirmWait')","unused confirmation window expires");
            await Script("click('requestExit');Date.now=()=>realNow()+662000");
            await Task.Delay(400);
            await Script("click('confirmWait')");
            Check(!engine.Running && !session.Active, "timed emergency exit");
            await Expect("!errs.length","no errors during emergency flows");
            await LoadPage(Page());
            await Script("click('btnOpenSettings');click('trial');id('hold').dispatchEvent(new KeyboardEvent('keydown',{key:' '}))");
            await Task.Delay(3300);
            Check(engine.hard && session.Active && engine.until - BackgroundEngine.Now <= 120000, "two-minute trial has a short native deadline");
            await Script("window.realNow=Date.now;Date.now=()=>realNow()+121000");
            await Task.Delay(550);
            await Script("click('tabBtnStats')");
            await Expect("id('statsTotalMeta').textContent.includes('1 session completed') && !errs.length", "completed trial and early exits counted separately");
            await LoadPage(Page());
            await Expect("id('statsTotalMeta').textContent.includes('1 session completed')", "statistics survive restart");
            await Script(@"click('btnModeClock');q('[data-day-preset=everyday]').click();
                for (const [side,offset] of [['Start',-600000],['End',600000]]) {
                    const at=new Date(Date.now()+offset);
                    const field=id('inputClock'+side+'Time');
                    field.value=[at.getHours(),at.getMinutes()].map(n=>String(n).padStart(2,'0')).join(':');
                    field.dispatchEvent(new Event('change'));
                }
                click('btnClockAutoToggle')");
            await Expect("id('guard').open && !id('focusCard').classList.contains('is-running')", "recurring lock requires consent");
            await Script("id('hold').dispatchEvent(new KeyboardEvent('keydown',{key:' '}))");
            await Task.Delay(3350);
            Check(engine.hard && session.Active,"recurring clock activates Hardcore with consent");
            await Script("click('btnClockAutoToggle');click('btnModeTimer');click('btnUseCheatDay')");
            Check(engine.hard && session.Active, "cannot toggle away a running Hardcore schedule");
            await Script("click('btnFocusMode');click('requestExit');window.realNow=Date.now;Date.now=()=>realNow()+301000");
            await Task.Delay(450);
            await Script("click('confirmWait')");
            await Task.Delay(1200);
            Check(!engine.Running, "emergency exit skips current schedule");
            await Expect("!errs.length","no schedule recovery errors");
        }


        async Task Compare()
        {
            var sizes = new[] { "360x800", "390x844", "430x932", "600x960", "820x1180", "1024x768", "1366x768", "1440x900", "1920x1080" };
            var only = Environment.GetEnvironmentVariable("FOCUS_VIEWPORT");
            if (!string.IsNullOrEmpty(only) && Array.IndexOf(sizes, only) >= 0) sizes = new[] { only };
            // Feed both pages the export's identical sample data, only in this visual regression test.
            var original = HideScrollbars(Encoding.UTF8.GetString(Bootstrap.Resource("original.html")));
            var fixture = Page().Replace("const initialApps = [];", "const initialApps = DEFAULT_APPS.map(a=>({...a}));")
                                .Replace("send({type:\"scan\"});","").Replace("const saved = boot.saved || {};", "const saved = {};");
            foreach (var version in new[] {"design", "app"})
            {
                await Web.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride","{}");
                var frozen = @"<script>const NativeDate=Date;
                    const anchor=new NativeDate(2026,11,14,7,45).getTime();
                    Date=class extends NativeDate { constructor(...args){if(args.length) super(...args);else super(anchor)} static now(){return anchor} };
                    </script><script>";
                await LoadPage((version=="design" ? original : fixture).Replace("<script>",frozen));
                foreach (string tab in new[] {"focus","selection","stats","clock"})
                {
                    if(tab=="selection") { await Script("click('tabBtnSelection')"); await Task.Delay(600); }
                    if(tab=="stats") { await Script("click('tabBtnStats')"); await Task.Delay(600); }
                    if(tab=="clock") { await Script("click('tabBtnFocus');click('btnModeClock')"); await Task.Delay(800); }
                    foreach (string size in sizes)
                    {
                        var pair = size.Split('x');
                        await Web.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride",
                            json.Serialize(new { width=int.Parse(pair[0]), height=int.Parse(pair[1]), deviceScaleFactor=1, mobile=false }));
                        await Task.Delay(350);
                        if (tab=="clock") await Expect("id('clockTlStartHandle').getBoundingClientRect().width>0 && id('inputClockEndTime').value==='20:00' && q('.day-pill')", "schedule controls present at "+size);
                        var capture = await Web.CallDevToolsProtocolMethodAsync("Page.captureScreenshot","{\"format\":\"png\",\"captureBeyondViewport\":true}");
                        var bytes = Convert.FromBase64String(json.Deserialize<Dictionary<string,string>>(capture)["data"]);
                        File.WriteAllBytes("bin/check/"+version+"-"+tab+"-"+size+".png",bytes);
                    }
                }
            }
        }
    }
}
#endif



