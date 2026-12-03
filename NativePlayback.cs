using System.Diagnostics;
using ArenaPrototype.MapCompatibility.Tribes.Wire;

static class NativePlayback
{
    static readonly object Gate = new();
    static Process active;
    public static void Start(string root, byte[] bytes, double seconds)
    {
        string exe = Path.Combine(Path.GetFullPath(root), "Tribes.exe");
        if (!File.Exists(exe)) throw new FileNotFoundException("The selected folder has no Tribes.exe.");
        var recording = TribesRecording.Parse(bytes);
        uint last = Math.Max(recording.Packets.LastOrDefault().TimeMs, recording.Moves.LastOrDefault().TimeMs);
        seconds = Math.Min(seconds, last / 1000.0);
        lock (Gate)
        {
            if (active != null && !active.HasExited) throw new InvalidOperationException("Close the current native playback window first.");
            string id = "t1studio" + Guid.NewGuid().ToString("N");
            string rec = Path.Combine(root, "recordings", id + ".rec"), script = Path.Combine(root, "config", id + ".cs");
            if (!Directory.Exists(Path.GetDirectoryName(rec)) || !Directory.Exists(Path.GetDirectoryName(script)))
                throw new DirectoryNotFoundException("The client needs config and recordings folders.");
            bool ownScript = false, ownRecording = false;
            void Clean()
            {
                if (ownScript) File.Delete(script);
                if (ownRecording) File.Delete(rec);
            }
            try
            {
                using (var f = new FileStream(rec, FileMode.CreateNew))
                {
                    ownRecording = true;
                    f.Write(bytes);
                }
                using (var f = new StreamWriter(new FileStream(script, FileMode.CreateNew)))
                {
                    ownScript = true;
                    string target = seconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                    f.WriteLine("function T1StudioAdvance() {");
                    f.WriteLine("  if (!$PlayingDemo || getSimTime() >= $T1StudioTarget) { $SimGame::TimeScale = 1; return; }");
                    f.WriteLine("  $SimGame::TimeScale = 8;");
                    f.WriteLine("  schedule(\"T1StudioAdvance();\", 0.1);");
                    f.WriteLine("}");
                    f.WriteLine("function T1StudioPlay() {");
                    f.WriteLine("  $PlayingDemo = true;");
                    f.WriteLine($"  playDemo(\"recordings/{id}.rec\");");
                    f.WriteLine("  cursorOn(MainWindow); GuiLoadContentCtrl(MainWindow, \"gui/Loading.gui\"); renderCanvas(MainWindow);");
                    if (seconds > 0) f.WriteLine($"  $T1StudioTarget = getSimTime() + {target}; T1StudioAdvance();");
                    f.WriteLine("}");
                    // Tribes runs +exec scripts before it starts ConsoleScheduler.
                    // Start playback after the main menu opens, and restore quickstart.
                    f.WriteLine("$T1StudioSavedQuickStart = $pref::quickstart;");
                    f.WriteLine("if (!isObject(ConsoleScheduler)) $pref::quickstart = false;");
                    f.WriteLine("function startMainMenuScreen() {");
                    f.WriteLine("  GuiLoadContentCtrl(MainWindow, \"gui/MainMenu.gui\");");
                    f.WriteLine("  cursorOn(MainWindow);");
                    f.WriteLine("  if (!$T1StudioStarted) {");
                    f.WriteLine("    $T1StudioStarted = true;");
                    f.WriteLine("    $pref::quickstart = $T1StudioSavedQuickStart;");
                    f.WriteLine("    schedule(\"T1StudioPlay();\", 0.5);");
                    f.WriteLine("  }");
                    f.WriteLine("}");
                    f.WriteLine("if (isObject(ConsoleScheduler)) {");
                    f.WriteLine("  $T1StudioStarted = true;");
                    f.WriteLine("  schedule(\"T1StudioPlay();\", 0.5);");
                    f.WriteLine("}");
                }
                var info = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetFullPath(root), UseShellExecute = false };
                info.ArgumentList.Add("+exec");
                info.ArgumentList.Add(id + ".cs");
                var p = new Process { StartInfo = info, EnableRaisingEvents = true };
                p.Exited += (_, _) => { try { Clean(); } catch (IOException e) { Console.Error.WriteLine(e.Message); } };
                p.Start();
                active?.Dispose();
                active = p;
            }
            catch { Clean(); throw; }
        }
    }
}
