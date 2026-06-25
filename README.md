# Spirit (PC)

Windows tray app that turns your Android phone into a wireless (or USB) trackpad full mouse control, scrolling, drag, pinch-zoom and edge gestures, with near zero perceptible latency.

This is the **receiver** half of Spirit. It listens for input from the [Spirit Android app](#) and replays it as real Windows mouse input via `SendInput`.

## What it does

- Runs quietly in the system tray no visible window
- Auto discovers your phone over WiFi (broadcasts a beacon every 2 seconds on every active network interface)
- Also supports a direct USB connection via `adb reverse`
- Translates incoming gesture events into native mouse movement, clicks, scroll, and zoom

## Requirements

- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (only needed to build from source the published `.exe` is self contained and needs nothing installed)

## Running it

### Option A download the prebuilt exe
Grab `Spirit.exe` from the latest [GitHub Actions run](../../actions) artifact (`spirit-pc-exe`). It's self contained no .NET install required on the machine running it. Just double click.

### Option B build from source
```powershell
git clone <this-repo>
cd Spirit-PC
dotnet run
```
The tray icon will appear (no window). Right click it to see your LAN IP and connection status.

## Connecting from the phone

**WiFi (default):** the phone app auto discovers this PC on the same network no setup needed on either side, as long as both devices are on the same WiFi/subnet.

**USB:** with the phone plugged in and USB debugging enabled, run once per session:
```powershell
adb reverse tcp:6824 tcp:6824
```
Then tap **"Connect via USB"** in the phone app. This tunnels the phone's `localhost:6824` through to this PC's listener.

## Architecture

| File | Responsibility |
|---|---|
| `Program.cs` | Tray icon (`NotifyIcon`), app entry point, no visible window |
| `TcpServer.cs` | Listens on port `6824`, parses incoming frames, dispatches to `InputSender` |
| `InputSender.cs` | P/Invoke wrapper around `user32.SendInput` — the actual cursor/click/scroll injection |
| `DiscoveryBeacon.cs` | Broadcasts `SPIRIT_HERE <port>` on UDP `6825`, once per active network interface |
| `Protocol.cs` | Wire format shared with the Android app (see below) |

## Wire protocol

Newline-delimited ASCII frames over TCP, port `6824`. Deliberately simple debuggable with `netcat`/PowerShell, no serialization library needed for this few opcodes.

```
MOVE dx dy        relative cursor delta
CLICK_L           left click
CLICK_R           right click
DRAG_START        mouse button down, held
DRAG_MOVE dx dy   move while button held
DRAG_END          mouse button up
SCROLL dy         vertical scroll
HSCROLL dx        horizontal scroll
ZOOM delta        Ctrl+Wheel (apps' universal pinch-zoom convention)
PING              keepalive, no-op
```

Test it manually without the phone app:
```powershell
$client = New-Object System.Net.Sockets.TcpClient("127.0.0.1", 6824)
$writer = New-Object System.IO.StreamWriter($client.GetStream())
$writer.AutoFlush = $true
$writer.WriteLine("MOVE 100 0")
```

## Known limitations

- One phone connection at a time
- No authentication anything that connects to port `6824` on your LAN can move your mouse. Fine for personal/trusted-network use; not hardened for anything public facing
- If you have multiple WiFi/Ethernet adapters active, discovery broadcasts on all of them should "just work," but firewall prompts may appear per adapter the first time

## License

GNU
