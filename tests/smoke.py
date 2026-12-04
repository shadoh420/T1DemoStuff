"""Test the browser workflow: 3D camera switching, direct 3D MP4/MKV export, cut-list reel, and attached video export."""

import argparse
import json
from pathlib import Path
import subprocess
import tempfile
import threading

from playwright.sync_api import sync_playwright, expect


def probe_video(ffprobe, path):
    return json.loads(subprocess.check_output([
        ffprobe, "-v", "error",
        "-show_entries", "stream=codec_type:format=duration",
        "-of", "json", str(path)
    ]))


def check(args, url, folder):
    capture = folder / "capture.mp4"
    subprocess.run([args.ffmpeg, "-v", "error", "-f", "lavfi", "-i",
                    "testsrc2=size=160x120:rate=20", "-f", "lavfi", "-i",
                    "sine=frequency=440", "-t", "4", "-c:v", "libx264", "-c:a",
                    "aac", str(capture)], check=True)
    with sync_playwright() as p:
        browser = p.chromium.launch(executable_path=args.browser, headless=True)
        page = browser.new_page()
        errors = []
        page.on("pageerror", lambda error: errors.append(str(error)))
        page.goto(url)
        page.locator("#files").set_input_files(args.rec)
        expect(page.locator("#name")).to_have_text(Path(args.rec).name)

        # Camera switching checks (3rd person, free cam, overview, 2D route)
        for mode, expected_label in [
            ("third", "3D · 3rd Person"),
            ("free", "3D · Free Cam"),
            ("first", "3D · 1st Person"),
            ("overview", "3D · Overview"),
            ("route2d", "2D Player route"),
            ("third", "3D · 3rd Person"),
        ]:
            page.locator("#camMode").select_option(mode)
            expect(page.locator("#view")).to_have_text(expected_label)

        # Direct 3D view MP4 and MKV export (no attached video required)
        page.locator("#exportSource").select_option("3d")
        page.locator("#exportRes").select_option("854x480")
        page.locator("#exportFps").select_option("30")
        page.locator("#from").fill("0.2")
        page.locator("#to").fill("1.2")
        for fmt in ["MP4", "MKV"]:
            page.locator("#format").select_option(label=fmt)
            with page.expect_download(timeout=30000) as download:
                page.locator("#export").click()
            output = folder / ("direct3d-" + download.value.suggested_filename)
            download.value.save_as(str(output))
            probe = probe_video(args.ffprobe, output)
            assert "video" in {s["codec_type"] for s in probe["streams"]}, probe
            assert abs(float(probe["format"]["duration"]) - 1.0) < 0.25, probe

        # Event selection & playback controls (if events exist)
        if page.locator("#events button").count() > 0:
            page.locator("#events button").first.click()
        page.locator("#play").click()
        expect(page.locator("#play")).to_have_text("Pause")
        page.locator("#back").click()
        page.locator("#play").click()

        # Cut list merge, save, reload, and batch highlight reel export
        page.locator("#from").fill("0.5")
        page.locator("#to").fill("1.5")
        page.locator("#keep").click()
        page.locator("#from").fill("1.0")
        page.locator("#to").fill("2.0")
        page.locator("#keep").click()
        expect(page.locator("#clips .strip")).to_have_count(1)
        with page.expect_download() as saved:
            page.locator("#saveList").click()
        cut_file = folder / "cuts.json"
        saved.value.save_as(str(cut_file))
        cut, = json.loads(cut_file.read_text())["cuts"]
        assert (cut["start"], cut["end"]) == (0.5, 2.0), cut
        page.get_by_role("button", name="Remove", exact=True).click()
        page.locator("#cutFile").set_input_files(str(cut_file))
        expect(page.locator("#clips .strip")).to_have_count(1)
        page.locator("#format").select_option(label="MP4")
        with page.expect_download(timeout=30000) as reel_dl:
            page.locator("#exportReel").click()
        reel_path = folder / reel_dl.value.suggested_filename
        reel_dl.value.save_as(str(reel_path))
        reel_probe = probe_video(args.ffprobe, reel_path)
        assert "video" in {s["codec_type"] for s in reel_probe["streams"]}, reel_probe
        assert abs(float(reel_probe["format"]["duration"]) - 1.5) < 0.25, reel_probe

        # Attached video export (with audio + video)
        page.locator("#media").set_input_files(str(capture))
        expect(page.locator("#video")).to_be_visible()
        page.wait_for_function("document.querySelector('video').duration > 0")
        page.locator("#offset").fill("0.25")
        page.locator("#offset").dispatch_event("change")
        page.locator("#from").fill("0.5")
        page.locator("#to").fill("2")
        for fmt in ["MP4", "MKV"]:
            page.locator("#format").select_option(label=fmt)
            with page.expect_download(timeout=20000) as download:
                page.locator("#export").click()
            output = folder / ("attached-" + download.value.suggested_filename)
            download.value.save_as(str(output))
            probe = probe_video(args.ffprobe, output)
            assert {s["codec_type"] for s in probe["streams"]} == {"audio", "video"}, probe
            assert abs(float(probe["format"]["duration"]) - 1.5) < 0.15, probe

        assert not errors, errors
        browser.close()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for option in ("app", "rec", "browser", "ffmpeg", "ffprobe"):
        parser.add_argument("--" + option, required=True)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory() as temp:
        proc = subprocess.Popen([args.app, "--no-browser", "--ffmpeg", args.ffmpeg],
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        try:
            for line in proc.stdout:
                if line.startswith("Open Demo Studio: "):
                    url = line.split(": ", 1)[1].strip()
                    threading.Thread(target=lambda: list(proc.stdout), daemon=True).start()
                    check(args, url, Path(temp))
                    print("PASS: 3D camera switching, direct 3D MP4/MKV, cut-list reel, and attached video MP4/MKV.")
                    return
            raise RuntimeError("The studio stopped before it supplied a local address.")
        finally:
            proc.terminate()
            proc.wait(timeout=10)


if __name__ == "__main__":
    main()
