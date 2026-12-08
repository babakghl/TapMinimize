# TapMinimize

A small Windows tray utility that minimizes assigned apps when you tap a key repeatedly. For example: Ctrl three times minimizes your chosen app, even while another app has focus.

## Run

Open **TapMinimize.exe**. No installer, Python, or additional packages are needed. Requires Windows 10/11 with .NET Framework 4.8 (normally included).

1. Click **Browse…** and select the actual app executable (`.exe`).
2. Choose a key and a tap count (2–6), then click **Add**.
3. Tap and release that key within the configured gap (500 ms by default).

Every visible, unminimized top-level window belonging to that exact executable path will be minimized. The app does not need focus. It will not launch an app that is closed.

Select a row to **Update** or **Remove** it. Uncheck **Enabled** in a row to disable it. Left and right Ctrl/Shift/Alt are treated alike. **Pause shortcuts** temporarily disables all assignments.

### Restore on repeat

Each row has a **Restore on repeat** checkbox. When enabled, the same shortcut restores the app if all its visible windows are minimized. Otherwise it minimizes the app's remaining restored windows. When disabled, the shortcut only minimizes. You can also set this option in the editor before adding or updating a row. Changes made directly in the table save immediately. Existing assignments keep their minimize-only behavior until you enable restore.

### Share a shortcut across apps

Assign the same key and tap count to as many different apps as you want. For example, assign **Ctrl x 3** to both your browser and PDF viewer: one sequence acts on both apps. Each app follows its own **Restore on repeat** setting. An identical app/shortcut assignment cannot be added twice. Different tap counts on the same key are recognized independently: with Ctrl x 2 and Ctrl x 3 assigned, the second tap triggers the first assignment and the third tap triggers the other.

Closing the window keeps the utility in the system tray. Double-click its tray icon to reopen it, or right-click and choose **Quit** to stop it. Only one instance can run at a time. It does not start automatically with Windows.

## Shortcut behavior

- Taps must be consecutive. Another key or a chord such as Ctrl+C resets the sequence.
- Holding a key does not count as multiple taps.
- Normal key events are passed through. Repeated letters, function keys, Alt, or Shift can still have their normal effects in the focused app. Ctrl is a useful default; Windows accessibility shortcuts still apply.
- Synthetic/injected input is ignored. Physical keyboard events are observed locally to recognize shortcuts; no keystrokes are recorded or transmitted.
- Apps that use a separate launcher or helper process need the `.exe` that actually owns their windows. Select the real executable rather than a shortcut or launcher.
- Windows can restrict interaction with elevated apps. If needed, run TapMinimize at the same privilege level as the target app. Protected apps and other desktop/session windows may be inaccessible.

Assignments are saved in `%LOCALAPPDATA%\TapMinimize\settings.xml`. They remain after restarting the utility. The executable is unsigned; Windows may display a reputation warning.

## Build from source

On Windows, run:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The build uses the .NET Framework compiler included with Windows and writes `TapMinimize.exe` in this folder. No NuGet dependencies or network access are required.

## Verify

```powershell
powershell -ExecutionPolicy Bypass -File .\test.ps1
```

Tests cover key normalization, timing, chords, held keys, interruption, reset, old/new settings, shared shortcut dispatch, exact process-path matching, and minimizing/restoring real windows in two separate app processes. Run in an interactive Windows desktop; window tests briefly open test windows. The global keyboard hook and tray behavior should also be checked manually with physical key presses.

GitHub Actions builds and uploads a Windows executable artifact for each push.
