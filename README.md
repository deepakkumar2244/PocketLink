# PocketLink

**Windows audio, Android file sharing, and USB phone mirroring.**  
By **DUOD Studio** · Version **0.2.0 Preview**

Listen to Windows audio through the earbuds connected to your Android phone. Send photos, videos or other files back to your PC over the same private network. For screen mirroring and mouse control, PocketLink can open the official scrcpy client over USB.

## Download

| Download | What you need |
| --- | --- |
| [PocketLink for Windows (.zip)](https://github.com/deepakkumar2244/PocketLink/releases/download/v0.2.0/PocketLink-Windows-0.2.0.zip) | Extract all files and open `PocketLink.exe`. Requires .NET Framework 4.7.2 or later. The EXE is unsigned. |
| [PocketLink 0.2 for Android (.apk)](https://github.com/deepakkumar2244/PocketLink/releases/download/v0.2.0/PocketLink-0.2.0-preview.apk) | Android 8.0 or newer. Installs separately from the earlier preview as **PocketLink 0.2**. |
| [scrcpy v5.2 for 64-bit Windows (.zip)](https://github.com/Genymobile/scrcpy/releases/download/v5.2/scrcpy-win64-v5.2.zip) | Optional, **Screens only**. Download is from Genymobile's official release, not the GitHub **Source code** ZIP. |
| [SHA-256 checksums](https://github.com/deepakkumar2244/PocketLink/releases/download/v0.2.0/SHA256SUMS.txt) | Compare the PocketLink downloads with `Get-FileHash <filename> -Algorithm SHA256`. For scrcpy checksums and other architectures, see [scrcpy's Windows guide](https://github.com/Genymobile/scrcpy/blob/v5.2/doc/windows.md). |

[Release notes and all assets](https://github.com/deepakkumar2244/PocketLink/releases/tag/v0.2.0)

## Screenshots

![PocketLink for Windows, dark theme showing Audio, Smart Share and Screens navigation](docs/windows-dark.png)

<details>
<summary>Show the light theme</summary>

![PocketLink for Windows in light mode](docs/windows-light.png)

</details>

*Screenshots use example connection details. Scan the QR shown in your running app.*

## Setup and workflows

### 1. PC audio → Android earbuds

1. Extract the Windows ZIP and open **PocketLink.exe**. Install the preview APK on Android and pair your earbuds to the **phone**, not the PC.
2. Put the PC and phone on the same **trusted private network**. Ethernet on the PC and Wi-Fi on the phone are fine if they connect to the same router. If Windows asks about the firewall, allow **Private networks** only.
3. In Windows **Audio**, select the PC's LAN address and click **Start sharing**. Leave **Test tone only** off for normal PC audio.
4. In **PocketLink 0.2** on Android, tap **Audio → Scan PC QR**. Allow camera access, scan the **Audio** QR, and play something on Windows.
5. Use **Disconnect** on Android or **Stop** on Windows when finished. If you stop and restart sharing on the PC, scan the new QR. Stop the older PocketLink instance before starting the new one if both use the same port.

**How switching works:** A fresh burst of PC audio can take temporary Android audio focus. When a phone app takes focus, PocketLink pauses PC playback without closing the connection. It can resume with live audio when focus returns or the phone goes quiet. Calls take priority. Switching depends on Android and the other app honoring [audio focus](https://developer.android.com/media/optimize/audio-focus); it is not a system-wide mute switch.

### 2. Android files → Windows with Smart Share

1. On Windows, open **Smart Share → Start receiving**.
2. On Android, open **Smart Share → Scan Smart Share QR**. This QR is separate from the Audio QR.
3. Tap **Choose photos or videos** or **Choose files**. Select one or more items in the system picker.
4. Completed files are saved to `%LOCALAPPDATA%\PocketLink\Received`. Click **Open received folder** to view them. Files are not opened automatically and existing files are not overwritten.

The preview supports up to 20 files per batch, 256 MiB per file and 512 MiB per batch. If interrupted, completed files stay saved. **Stop receiving** closes the session and revokes that QR.

### 3. Android screen → Windows over USB

1. [Download `scrcpy-win64-v5.2.zip`](https://github.com/Genymobile/scrcpy/releases/download/v5.2/scrcpy-win64-v5.2.zip) and choose **Extract All**. Keep `scrcpy.exe`, `adb.exe` and the other bundle files together.
2. On your Android phone, enable **Developer options → USB debugging**. Use a USB **data** cable and approve only your own PC on the phone.
3. On Windows, open **Screens → Select scrcpy.exe** and choose it from the extracted folder.
4. Keep **Allow mouse and keyboard control** unchecked for view-only, or check it to control the phone. Click **Open phone screen**.

The screen opens in a **separate scrcpy window**. PocketLink does not start wireless debugging, forward scrcpy audio, or enable automatic clipboard sync. This feature is **not** an extended Windows monitor and does not remote-control Windows from Android.

## Troubleshooting

- **QR not working:** Check the tab and scan the fresh QR from that session. Avoid isolated guest networks, and do not post active QR screenshots.
- **No PC sound:** Check the Windows default output, Android media volume and Bluetooth earbud routing. Confirm the relay is not in Test Tone mode, and stop another PocketLink instance if it is already sharing.
- **Audio doesn't switch:** On one pairing, play PC audio, then start phone video and check the PC relay stays connected. Then start a fresh PC sound after an idle gap. Test with Screens closed first. Android apps that ignore audio focus can still mix audio.
- **USB screen won't open:** Check the data cable, approval prompt and that only one USB Android device is connected. Choose the extracted scrcpy folder, not the source ZIP.

## Build from source

- **Windows:** Run `powershell -File .\Windows\build.ps1` from the repository root. Output: `Windows\dist\PocketLink.exe`. The script uses the Windows .NET Framework compiler and pinned NAudio/QRCoder versions.
- **Android:** Open `Android/` in Android Studio with Android SDK 36 and JDK 17+. The public preview APK uses a preview signer and a separate package ID; other signatures cannot update it in place.
- **Network:** Audio uses TCP **49827** and Smart Share **49826** on the selected private IPv4 address. Both use TLS 1.2 with a certificate pin taken from the QR. Keep it private. Do not forward these ports to the internet.
- **Verification:** Windows launch, layout, theme switching, TLS tone and WASAPI loopback were tested. Android compiled and APK signatures were verified. Switching timing tests passed; physical Android audio switching still needs device-specific testing. Smart Share was also exercised on a phone in the earlier preview.
- **Credits:** PocketLink builds on [Pocket Audio Relay](https://github.com/deepakkumar2244/PocketAudioRelay). Dependency notices: [NAudio](Windows/NAudio-LICENSE.txt), [QRCoder](Windows/QRCoder-LICENSE.txt), [ZXing](Android/app/src/main/assets/ZXING-LICENSE.txt). scrcpy is a separate Genymobile project and is not bundled.
