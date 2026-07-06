# DayZ Chat Reader

A high-performance, overlay-free companion application for **DayZ** that reads, filters, and speaks in-game chat messages out loud. It is designed to run on a second monitor or in the background, utilizing Windows native screen capture and OCR (Optical Character Recognition) technologies without interfering with the game process or violating BattleEye rules (zero memory writing/reading).

---

## Features

- 🖥️ **Smart Screen Capture**: Captures the DayZ game window directly using Windows Graphics Capture. Automatically falls back to monitor capture if the game is running in exclusive fullscreen mode.
- 🔍 **Real-Time OCR**: Utilizes the built-in Windows Media OCR engine to process text with minimal latency (~20–30ms per frame).
- 🎙️ **Natural Text-To-Speech (TTS)**: Automatically reads incoming chat messages out loud using high-quality Windows "OneCore" voices. Includes on-the-fly voice selection from a dropdown menu.
- ⚡ **Fuzzy Deduplication**: Employs Levenshtein edit distance logic to filter out minor OCR jitter and character misreads (e.g. ignoring `preform_tbat` vs `preform that` duplicates).
- 🚫 **Keyword Filtering & Blacklist**: Instantly ignores server/admin spam or specific channels (such as `[VPPAT]`, `(Global)`, or `(Admin)`) so they never clutter your log or interrupt your gameplay.
- 🔗 **Auto-Attach & Auto-Disconnect**: Automatically detects when DayZ starts or closes, docking and releasing hooks dynamically to save CPU/GPU resources.
- 📐 **DPI-Aware Region Picker**: Minimizes into a transparent overlay that spans multiple monitors to let you easily draw a crop box over the game's chat area.

---

## How It Works

Unlike traditional overlays or mods, **DayZ Chat Reader** does not read game memory, inject DLLs, or modify game files. It captures the screen region you specify, processes the pixels locally using OpenCV morphology, runs Windows OCR, and routes the text to your speakers/chat log. It is 100% safe from anti-cheat bans.

---

## Installation & Setup

### Prerequisites
- **OS**: Windows 10 (version 1803 or newer) or Windows 11.
- **Runtime**: .NET 10.0 SDK/Runtime (or compatible .NET Desktop Workload).
- **OCR Language Pack**: Ensure the English (or your preferred language) pack is installed in Windows:
  *Settings → Time & Language → Language → Add a preferred language (with Speech features)*.

### Building from Source
1. Clone the repository:
   ```bash
   git clone https://github.com/yourusername/DayZChatReader.git
   ```
2. Open the solution in **JetBrains Rider** or **Visual Studio**.
3. Restore NuGet packages and build the project under the `x64` platform.

---

## How to Use

1. Launch DayZ.
2. Open **DayZ Chat Reader**. The app will automatically scan and attach to the game window.
3. Click **Set Region**. The app window will temporarily hide.
4. Click and drag a bounding box over the in-game chat area on your screen. Release the mouse to confirm.
5. In the toolbar:
   - Check **Read Chat (TTS)** to enable text-to-speech.
   - Choose a natural-sounding voice from the dropdown list.
   - Add keywords to the **Filter** box (separated by commas) to block spam.
6. The app will save your config automatically. It will now continuously log and speak new chat messages in real time!

---

## Configuration & Logs

All configurations and generated logs are stored locally in your Windows AppData folder:
- **Settings File**: `%APPDATA%\DayZChatReader\config.json`
- **Session Chat Logs**: `%APPDATA%\DayZChatReader\chatlog.jsonl` (JSON Lines format)

---

## Technical Architecture

- **WPF**: Presentation layer using modern dark styling.
- **Vortice.Direct3D11 / Windows.Graphics.Capture**: Ultra-fast DirectX frame pipeline for capturing frame buffers.
- **OpenCvSharp4**: Performs HSV color-space masking and morphology (dilation/erosion) to isolate colored text on complex backgrounds before running OCR.
- **Windows.Media.Ocr**: Standard UWP-bridged OCR engine.
- **System.Speech**: Bridges high-quality Windows speech synthesis to WPF. Includes registry cloning utility to expose natural OneCore voices.

---

## License

This project is licensed under the MIT License - see the LICENSE file for details.
