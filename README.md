# Calendar Wallpaper & To-Do

A lightweight, native Windows desktop wallpaper and interactive To-Do widget inspired by Swiss editorial calendar posters.

## Previews

| December | August |
| :---: | :---: |
| ![December Preview](previews/december.png) | ![August Preview](previews/august.png) |

![February Preview](previews/february.png)

## Features
- **Daily Auto-Sync**: Automatically updates the date metadata (`Days`, `Weekends`, `Begins`/`Ends`, `Issue`, `Year`) and giant day number at midnight and on wake from sleep.
- **Monthly Color Palettes**: 12 curated editorial palettes that transition automatically on the 1st of each month.
- **Interactive Bottom-Left To-Do Grid**: Up to 10 tasks in a 2-column × 5-row layout pinned directly to your desktop. Tap to edit, check off, add, or delete tasks (saved automatically to `todos.json`).
- **Non-Interactive Everywhere Else**: The rest of the wallpaper is 100% click-through and stays behind all normal app windows.
- **Zero Dependencies**: Single native Windows executable built on `.NET Framework 4` (built into Windows 10/11).

## Quick Start
1. Download `CalendarWallpaper.exe` from **Releases** (or build it from source below).
2. Place `CalendarWallpaper.exe` in its own folder (e.g. `Documents\CalendarWallpaper\`).
3. Double-click `CalendarWallpaper.exe`. *(If Windows SmartScreen appears for a downloaded `.exe`, click **More info → Run anyway**.)*
4. Right-click the system tray icon to:
   - **Sync Wallpaper Now**
   - **Toggle Big Number (Month / Day)**
   - **Start with Windows**
   - **Exit**

## Build from Source
No external SDKs required on Windows 10/11:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This compiles `CalendarWallpaper.cs` using the built-in .NET Framework `csc.exe` compiler and outputs `CalendarWallpaper.exe`.
