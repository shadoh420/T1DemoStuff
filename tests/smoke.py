"""Test the browser workflow with a local demo and a generated video."""

import argparse
import json
from pathlib import Path
import subprocess
import tempfile

from playwright.sync_api import sync_playwright, expect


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
        expect(page.locator("#events button").first).to_be_visible()
        page.locator("#events button").first.click()
        page.locator("#play").click()
        expect(page.locator("#play")).to_have_text("Pause")
        page.locator("#back").click()
        page.locator("#play").click()
        page.locator("#media").set_input_files(str(capture))
        expect(page.locator("#video")).to_be_visible()
        page.wait_for_function("document.querySelector('video').duration > 0")
        page.locator("#offset").fill("0.25")
        page.locator("#offset").dispatch_event("change")
        page.locator("#from").fill("0.5")
        page.locator("#to").fill("2")
        page.locator("#keep").click()
        page.locator("#from").fill("1")
        page.locator("#to").fill("2.5")
        page.locator("#keep").click()
        expect(page.locator("#clips .strip")).to_have_count(1)
        with page.expect_download() as saved:
            page.locator("#saveList").click()
        cut_file = folder / "cuts.json"
        saved.value.save_as(str(cut_file))
        cut, = json.loads(cut_file.read_text())["cuts"]
        assert (cut["start"], cut["end"]) == (.5, 2.5), cut
        page.get_by_role("button", name="Remove", exact=True).click()
        page.locator("#cutFile").set_input_files(str(cut_file))
        page.locator("#clips button").first.click()
        expect(page.locator("#from")).to_have_value("0.5")
        page.locator("#to").fill("2")
        for fmt in ["MP4", "MKV"]:
            page.locator("#format").select_option(label=fmt)
            with page.expect_download(timeout=15000) as download:
                page.locator("#export").click()
            output = folder / download.value.suggested_filename
            download.value.save_as(str(output))
            probe = json.loads(subprocess.check_output([args.ffprobe, "-v", "error",
                "-show_entries", "stream=codec_type:format=duration", "-of", "json", str(output)]))
            assert {s["codec_type"] for s in probe["streams"]} == {"audio", "video"}, probe
            assert abs(float(probe["format"]["duration"]) - 1.5) < .12, probe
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
                    check(args, line.split(": ", 1)[1].strip(), Path(temp))
                    print("PASS: real demo import, event selection, playback, MP4, and MKV.")
                    return
            raise RuntimeError("The studio stopped before it supplied a local address.")
        finally:
            proc.terminate()
            proc.wait(timeout=10)


if __name__ == "__main__":
    main()
