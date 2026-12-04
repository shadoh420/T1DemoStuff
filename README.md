# T1 Demo Studio

T1 Demo Studio is a local tool for Starsiege: Tribes client recordings. Use it to find events across recordings, inspect player routes, and export video clips. The studio reads native `.rec` files. It runs in a browser on your computer.

## Requirements

- Install the .NET 8 SDK or a compatible newer SDK.
- Use Edge or Chrome for window capture.
- For native playback, use a Windows Tribes client that supports `+exec` and `playDemo`. The client needs the mission and its assets.
- For video capture preparation and clip export, use FFmpeg with H.264 and AAC encoding support. Put FFmpeg on the search path or supply its path. On Windows, the studio can also use the FFmpeg executable in the standard Shotcut installation folder.

## Start the studio

1. Open a terminal in the project folder.
2. Run the command below. Replace the example path with your Tribes installation folder.

```powershell
dotnet run --project T1DemoStudio.csproj -- --tribes "C:\Games\Tribes"
```

The studio opens a local browser page. Keep the terminal open during the session. You can omit `--tribes` to use the route viewer alone. Use `--ffmpeg "C:\Tools\ffmpeg.exe"` to select an encoder. Use `--no-browser` to show the local address in the terminal.

To create the Windows executable, run `dotnet build -c Release`. Drop a recording on `bin\Release\net8.0\T1DemoStudio.exe`. If the recording is in a game installation's Recordings folder, the studio can locate Tribes.exe there.

## Find a moment

1. Drop one or more recordings on the page.
2. Select an event type or enter search text. The search includes all open recordings.
3. Select a result. The studio selects the recording and marks five seconds before the event and three seconds after it.
4. Use the timeline to change the position. Use **Set in** and **Set out** to change the clip limits.
5. Select **Keep clip** to add the range to the cut list. The studio combines overlapping ranges from the same recording.
6. Select **Save cut list** to save the ranges from this session.

To continue in a new session, open the original recordings. Then select **Open cut list**. Select a saved range to return to that clip.

The route view shows the recorded player from above. A **Midair** event requires a disc or grenade hit report from the server. **Kill** and **Capture** events also use server reports. These reports depend on the server mod. A **Death** event uses a server report or a change in the player state. A **Trigger** event records a button press. A **Midair mention** contains the word “midair” or “mid-air” in game text. This text alone does not confirm a hit.

An unsupported packet stops the world index. The status shows the stop time. The studio continues to read input and independent messages from later packets. The event list for this interval can be incomplete.

## Capture the game

1. For a full capture, set the timeline to zero. For a highlight, select the start of the clip.
2. Select **Play in Tribes**. The client uses the original game graphics and sound. It advances at increased speed to the selected time.
3. Select **Record window** in the studio.
4. Select the capture source in the browser. For game sound, select a source that supports audio. Enable audio sharing in the browser.
5. Select **Stop capture** at the end of the recording. The browser saves a WebM file. The studio attaches the file to the selected demo.
6. Close the game before you close the studio. The studio removes its temporary script and recording when the game exits.

The browser and Windows control which sources can supply audio. The studio shows a message if the source has no audio track. A screen share with system audio can include sound from other applications. For long matches, you can record the game in OBS and select **Open capture**. Window capture in the studio keeps the current recording in memory until you stop it.

## Align and export a clip

1. Find the same event in the demo and in the video.
2. Subtract the demo time from the video time. Enter the result in **Video time at demo zero**. For example, use `-8` if a demo event at 20 seconds occurs at 12 seconds in the video.
3. Set the clip limits in demo seconds.
4. Select **MP4** or **MKV**.
5. Select **Export**. The browser downloads the clip. The clip contains audio if the source has an audio track.

Use a capture interval made at normal speed. A single time offset cannot correct a speed change or a pause inside that interval. The timeline can seek in the route view and in an attached video. The native client opens a separate window. It reads the recording from the start to rebuild the world.

## Read the index from a terminal

```powershell
dotnet run --project T1DemoStudio.csproj -- --index "C:\Demos\match.rec"
```

The command writes JSON to standard output. The index contains milliseconds, event types, message text, route positions, and packet counts. The input limit for the browser is 128 MiB per demo.

## License

See [LICENSE](LICENSE) for the GNU General Public License version 3. See [THIRD-PARTY.md](THIRD-PARTY.md) for the decoder notice. Supply your own game installation and recordings.
