# Decisions

One line per team decision, newest first: `date — decision — who decided`.

- 2026-12-27 — Screenshots show a "Screenshot saved" alert, without a button until Copy text is built, even though Windows may show its own popup — David (System modules)
- 2026-12-27 — A download alert only offers what Cove can do; for now that's Convert on HEIC photos — David (System modules)
- 2026-12-27 — The song-change alert has one button, Next, not card S-06's Pause and Next, because the pill shows at most one — David (System modules)
- 2026-12-27 — The song-change alert shows for the normal 4 s, not card S-06's 3 s — David (System modules)
- 2026-12-27 — A switched-off module has no tile in the Menu and its panel doesn't open; grey only means "not built yet" — Qadeer (Lead)
- 2026-12-27 — The Menu always shows the design's seven tiles; one without a panel yet is greyed out and lights up by itself once a panel has its letter, and a panel with any other letter gets a tile after them — Qadeer (Lead)
- 2026-12-27 — Ctrl+Alt+Space while a panel is open switches to the Menu and closes that panel; if that was Files with a list, D brings the same list back instead of reading Explorer. The panels' own shortcuts still just close it — Qadeer (Lead)
- 2026-12-27 — Esc on a panel's first step closes it, also when it was opened from the Menu — Qadeer (Lead)
- 2026-12-27 — Converting a video to GIF takes its first 10 s until the Files panel can choose a start and end, and the file's row says so — Qadeer (Lead)
- 2026-12-27 — On a PC without ffmpeg, the Files panel says "Can't convert" for video and audio instead of failing each time — Qadeer (Lead)
- 2026-12-27 — Copied files are read with the Win32 clipboard functions, not WPF's Clipboard, so a busy clipboard never freezes Cove: 3 tries, 50 ms apart, then no paste link — Muhammad (File engine)
- 2026-12-27 — The drop zone's only clipboard reader is the File engine's live listener (C-10's re-check-on-return reader is removed); it runs only while the drop zone shows — Muhammad (File engine)
- 2026-12-27 — While the mouse is on an alert its countdown pauses and nothing replaces it or merges into it; a mouse already lying there when it appears counts only once it moves — Qadeer (Lead)
- 2026-12-27 — A more important alert takes over the pill at once, and the one it replaced comes back afterwards — Qadeer (Lead)
- 2026-12-27 — The alert queue words merged alerts itself ("3 files downloaded", "Saved 4 files", "2 timers done"; for songs and the mic only the newest shows) and gives counted ones no button; failures never merge, nor does a job that couldn't convert every file — Qadeer (Lead)
- 2026-12-27 — The Files module no longer groups downloads itself: each publishes its alert straight away and the alert queue merges them — Qadeer (Lead)
- 2026-12-27 — ffmpeg isn't committed: tools/get-ffmpeg.ps1 downloads one pinned GPL build (BtbN month-end build, hash-checked; GPL for libx264) into the git-ignored tools/ffmpeg/ — team
- 2026-12-27 — Copied files are offered in the Files panel's drop zone ("Paste 2 copied files", Ctrl+V), not loaded by themselves; `IFileSource` returns only the Explorer selection — Qadeer (Lead)
- 2026-12-27 — Files actions the engine can't do yet are greyed out or say "Can't convert", and are switched on in one place (`App.CanDo`) as each card lands — Qadeer (Lead)
- 2026-12-27 — C-14's command bar gets a `cancel` command, the keyboard way to stop running jobs — Qadeer
- 2026-12-27 — A failed job's alert offers Retry and "Copy details", which copies the technical error for bug reports and confirms with an "Error details copied" alert; no details window — Muhammad (File engine)
- 2026-12-27 — F-10's done-when is checked with a photo another app has locked, since .docx files can't be converted in v1.0; Retry inside the app waits for C-10 — Muhammad (File engine)
- 2026-12-27 — Jobs where only some files failed keep their "Saved … Couldn't convert …" alert, without Retry, for now — Muhammad (File engine)
- 2026-12-27 — A drop adds at most 1,000 files, so dropping something like a whole drive can't swamp the panel — Muhammad (File engine)
- 2026-12-27 — A dropped folder adds only the files directly inside it unless the "include subfolders" setting is on (off by default) — Muhammad (File engine)
- 2026-12-27 — Drops skip shortcuts (.lnk, .url) and files or subfolders marked Hidden or System, as Explorer does — Muhammad (File engine)
- 2026-12-27 — Explorer selection skips selected folders (files only) for now; revisit now that F-08 can expand folders — Muhammad (File engine)
- 2026-12-25 — The Files panel follows the design's three steps (actions, drop zone, files), not card C-09's single panel — Qadeer (Lead)
- 2026-12-25 — Convert has a row of format buttons per kind of file, not a drop-down per file — Qadeer (Lead)
- 2026-12-25 — The Files panel has no pin button until C-16 and no "More" action, since its tools are version 1.1 — Qadeer
- 2026-12-25 — Controls use WPF-UI's styles app-wide, with Cove's UI kit on top — Qadeer (Lead)
- 2026-12-25 — The pill keeps a solid theme colour for now; acrylic becomes a time-limited try in C-15 — Qadeer
- 2026-12-25 — The pill has the design's shadow; clicks on its faint edge reach the pill, not the app underneath — Qadeer
- 2026-12-25 — Files in a panel are plain 36 px rows, as in the design, not cards — Qadeer
- 2026-11-21 — C#, .NET 10, WPF — team
