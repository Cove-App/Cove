# tools

Cove converts video and audio with **ffmpeg**, which it bundles rather than expecting on PATH (CLAUDE.md 7 and 11.3).
The build is about 200 MB, so it isn't committed: `tools/ffmpeg/` is git-ignored, and a script downloads it.

## Getting ffmpeg

Run this once after cloning, from the repo folder:

```powershell
powershell -ExecutionPolicy Bypass -File tools/get-ffmpeg.ps1
```

It downloads one pinned build, checks its SHA-256 hash against the one the publisher lists, and puts
`ffmpeg.exe`, `ffprobe.exe`, `LICENSE.txt` and `VERSION.txt` in `tools/ffmpeg/`. Run it again after the
pinned version changes; `-Force` downloads again even when the version is already there.

## The pinned build

- **Version:** ffmpeg n8.1.3-1018-g945159fc5b (release branch 8.1)
- **From:** [BtbN/FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds), release `autobuild-2026-11-30-12-45`,
  file `ffmpeg-n8.1.3-1018-g945159fc5b-win64-gpl-8.1.zip`
- **License:** GPL. The GPL build, not the LGPL one, because only it has libx264, which MP4 output and
  two-pass Compress need. Cove runs ffmpeg as a separate program and doesn't link it, so Cove's own license
  is unaffected. The license file is copied next to the binaries and ships with them in the installer.
- **Source code:** ffmpeg's source for this build is FFmpeg commit `945159fc5b` (release branch 8.1), built
  with the scripts in BtbN/FFmpeg-Builds; both are public on GitHub.
- **Why this one:** BtbN keeps each month's last build for two years, but daily builds for only 14 days, so a
  month-end build stays downloadable.

To change the version, update `$Version`, `$Url` and `$Sha256` in `get-ffmpeg.ps1` together (copy the hash
from that release's `checksums.sha256`) and log it in `docs/decisions.md`.
