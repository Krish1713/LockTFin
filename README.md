# Lock TF in

A local Windows focus timer and app blocker by Krish Patel. Set a timer, schedule daily sessions, track progress or use Hardcore Mode for a stronger commitment.

[Download Windows setup](https://github.com/Krish1713/LockTFin/raw/refs/heads/main/LockTFIn-Setup.exe) · [Privacy policy](PRIVACY.md) · [Issues](https://github.com/Krish1713/LockTFin/issues) · [Build instructions](BUILD.md)

## License and feedback

This project is source-available under the [Lock TF in Noncommercial Attribution License](LICENSE). You may use, modify and share it for noncommercial purposes with credit to Krish Patel. Keep the license, identify changes and include the project link. Commercial use requires separate permission. Third-party components retain their own terms.

Report bugs or accessibility barriers in [GitHub Issues](https://github.com/Krish1713/LockTFin/issues). Please include steps to reproduce and the relevant Windows or browser version. Reports are public. Leave out recovery keys, personal paths and unredacted data.

## Requirements

Use Windows 10 or 11 with .NET Framework 4.8 and the Microsoft Edge WebView2 Runtime installed. The app is unsigned. It works locally and needs no administrator access, account or server.

## Install or remove

Download LockTFIn-Setup.exe and run it. Choose a new or empty writable folder or keep the default under %LOCALAPPDATA%\Programs\Lock TF in. Click Install, then Open app. You can also launch Lock TF in from Start.

To uninstall, finish your session, quit from the tray, then run the setup file again or select Lock TF in under Windows Settings > Apps. Confirm Uninstall. This removes the installed files, Start menu shortcut and matching startup entry. Settings, history and recovery information stay in %LOCALAPPDATA%\FocusMode for reinstalls. Unrelated files remain untouched.

The separate FocusMode-Windows.zip is a standalone build. Extract it and run FocusMode.exe. Older standalone copies are not registered installations. Close them before using Setup, and choose a different folder.

## Your first session

1. Open Selection and choose the apps you want to block. New suggestions start on Allowed. Block all and Clear affect their category. Media suggestions appear under Social. To add a missing app, enter its name or executable filename and select its Windows executable if prompted.
2. Choose Timer for a 5–90 minute countdown or Clock for a schedule. Start a session and check that your selected apps are restricted.
3. In Settings, Strict Focus Lock freezes the list during a session, including while paused. Hardcore Mode also locks the timer, pause, exit, cheat day, schedule, and reset controls.
4. Open Statistics to see total time, completed sessions, streaks, this week and a monthly calendar. Select a day to see its details. Time spent before an early exit still counts. Only sessions that reach their deadline count as completed. Time is based on the session clock, including sleep. Overnight sessions split time at local midnight. Completion triggers confetti unless Windows requests reduced motion. The chime is optional.

## Closing the window

During any running session, X and Alt+F4 hide the window in the Windows notification area. Restrictions continue. Double-click the tray icon or launch FocusMode again to reopen. Right-click the tray icon for Emergency unlock during a Hardcore session. End the session before quitting. With no running session, X quits the app and future schedules wait until you reopen it.

Hover at the upper right to show Minimize, Fullscreen and Close. Press F11 to toggle fullscreen or Esc to leave it. Drag empty header space to move the window and double-click it to maximize.

Open at sign-in is optional and off by default. It registers this executable for your Windows account. Keep the executable in place and turn the setting off before moving or deleting it. Reopening the app restores unexpired sessions. The app cannot enforce restrictions before it starts.

## Hardcore Mode

Turn on Hardcore Mode in Settings. Create a recovery key, write it down away from this PC and confirm you saved it. Only a verifier is stored in preferences. Choose a delay of 1, 5, 10 or 15 minutes and a session limit of 4, 8, 12 or 25 hours. Try the two-minute trial first. To start, hold the confirmation button for three seconds with the pointer, Space or Enter.

Hardcore Mode turns Clock Auto off until you explicitly confirm a recurring schedule. Changing the times, days, delay or limit requires a new confirmation. A scheduled session may start immediately if the current time is in its window.

Choose Emergency unlock in Focus or from the tray.

- Temporary access lets you choose one blocked app. Wait one minute and confirm. That app becomes available for five minutes or until the session ends, whichever comes first.
- End session starts your chosen delay. Confirm when it finishes to end this occurrence. You can close the dialog while waiting. Open it again to confirm. Both requests expire 60 seconds after becoming ready.
- Use recovery key ends the session immediately, consumes the key and switches Auto off. Create a new key before the next Hardcore session. If the key is lost, use the timed exit.

Canceling a pending request counts as a distraction resisted. Statistics also shows weekly Hardcore completions, app passes and early exits.

## Clock and cheat days

Keep Clock selected and FocusMode running for automatic starts. Use the start and stop fields, presets or timeline. The handles support arrow keys in 15-minute steps and Shift+arrow in one-hour steps. Auto uses Windows local time and the selected start days. A Friday window from 10 PM to 2 AM ends on Saturday even when Saturday is unchecked. Equal times or no selected days suspend Auto. Starting manually runs until the next stop time. Exiting a scheduled session skips that occurrence. Pausing an ordinary clock session preserves the deadline.

A cheat day releases apps for the current date. Ending it early still uses the allowance. Weekly limits reset on Monday. Monthly, quarterly and yearly limits follow the calendar. Total never resets automatically. Cheat days can bridge a streak without adding a focused day. Restore defaults clears preferences, statistics, keys, cheat history and app selections.

## Local data and limits

Preferences, history and the WebView2 profile stay in %LOCALAPPDATA%\FocusMode. Launch with --portable for a separate FocusModeData folder beside the executable. Local discovery reads app registrations, Start menu entries, Store entries and process names. The scan does not upload data.

Blocking matches executable names across folders. Browser rules affect desktop windows, not individual sites. Games and launchers may require separate selections. FocusMode minimizes existing windows and asks newly launched selected windows to close. It never force-terminates processes or dismisses save prompts. Some elevated, protected, shared-host or windowless apps may be inaccessible. A window can appear briefly or ignore the request.

Hardcore Mode is a voluntary local commitment. It leaves Task Manager, essential Windows controls and shutdown available. Force-stopping the process, changing the system clock or editing local data can bypass restrictions.
