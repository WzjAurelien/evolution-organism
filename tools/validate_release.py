#!/usr/bin/env python3
"""Run the built macOS player against isolated worlds, never the ordinary save."""
import argparse
import hashlib
import json
import plistlib
import subprocess
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "v1/evolution-organism"


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()



def observation_window(data, world):
    selection = data.get("selection") or {}
    epoch = selection.get("from", world.get("time", 0)-data.get("simulationSeconds", 0))
    minimum_id = data.get("initialNextId")
    known = [r for r in world.get("lifeRecords", []) if not r.get("imported") and r.get("mother", 0) > 0
             and (r.get("id", 0) >= minimum_id if minimum_id is not None else r.get("bornAt", -1) > epoch)]
    newborn_rows = [row for row in selection.get("cohorts", []) if not row.get("presentAtStart")]
    if newborn_rows:
        if sum(row.get("born", 0) for row in newborn_rows) != data.get("births"):
            raise RuntimeError("Selection audit loses or duplicates births")
        if selection.get("liveEntries") != data.get("alive") or selection.get("maxLiveEntries", 0) > data.get("capacity", 256):
            raise RuntimeError("Selection audit retains dead entries or exceeds population budget")
    return known, newborn_rows

def execute(executable, output, name, arguments, timeout, graphical=False):
    report = output / (name + ".json")
    log = output / (name + ".log")
    flags = [] if graphical else ["-batchmode", "-nographics"]
    command = [str(executable), *flags, *arguments, "-logFile", str(log),
               "-screen-width", "1600", "-screen-height", "1000", "-screen-fullscreen", "0"]
    samples = []
    started = last_notice = time.monotonic()
    with log.open("w") as stream:
        process = subprocess.Popen(command, stdout=stream, stderr=stream)
        try:
            while process.poll() is None:
                now = time.monotonic()
                if now - started > timeout:
                    raise TimeoutError(name + " exceeded its isolated test deadline")
                if graphical:
                    rss = subprocess.run(["/bin/ps", "-o", "rss=", "-p", str(process.pid)],
                                         capture_output=True, text=True)
                    if rss.stdout.strip().isdigit() and now - started >= 3:
                        samples.append(int(rss.stdout.strip()) / 1024)
                if now - last_notice >= 25:
                    last_notice = now
                    progress = Path(str(report) + ".progress.json")
                    latest = None
                    if progress.exists():
                        try:
                            history = json.loads(progress.read_text()).get("samples", [])
                            latest = history[-1] if history else None
                        except (ValueError, OSError):
                            pass
                    print(json.dumps({"event": "progress", "case": name, "wallSeconds": round(now-started),
                                      "simulationTime": latest.get("time") if latest else None,
                                      "alive": latest.get("alive") if latest else None}), flush=True)
                time.sleep(.4)
        finally:
            if process.poll() is None:
                process.terminate()
                try:
                    process.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()
    data = json.loads(report.read_text()) if report.exists() else {}
    os_memory = {"samples": len(samples), "meanRssMiB": sum(samples)/len(samples) if samples else None,
                 "maxRssMiB": max(samples) if samples else None}
    if graphical:
        (output / (name + "-os.json")).write_text(json.dumps(os_memory, indent=2))
    print(json.dumps({"event": "finished", "case": name, "exit": process.returncode,
                      "passed": data.get("passed", data.get("populationGatePassed")),
                      "wallSeconds": round(time.monotonic()-started, 2)}), flush=True)
    if process.returncode != 0 or not data:
        raise RuntimeError(name + " failed; inspect " + str(log))
    return data, os_memory


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["mechanics", "ecology", "performance"])
    parser.add_argument("--app", type=Path, default=PROJECT / "Builds/EvolutionOrganismDemo.app")
    parser.add_argument("--source", type=Path, default=ROOT / "Playgrounds/v17-initial-world.json")
    parser.add_argument("--output", type=Path, default=PROJECT / "Validation/development-v19/release")
    parser.add_argument("--seconds", type=float)
    parser.add_argument("--fresh-seed", type=int, help="Start ecology from 32 founders instead of loading --source")
    options = parser.parse_args()
    if options.seconds is not None and (not options.seconds > 0 or options.seconds > 100000):
        parser.error("--seconds must be positive and at most 100000")
    if options.fresh_seed is not None and options.mode != "ecology":
        parser.error("--fresh-seed is only valid for ecology")
    output = options.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    info = plistlib.loads((options.app / "Contents/Info.plist").read_bytes())
    executable = (options.app / "Contents/MacOS" / info["CFBundleExecutable"]).resolve()
    assembly = options.app / "Contents/Resources/Data/Managed/Assembly-CSharp.dll"
    manifest = {"mode": options.mode, "version": info.get("CFBundleShortVersionString"),
                "assemblySha256": digest(assembly), "sourceSha256": digest(options.source) if options.fresh_seed is None else None,
                "freshSeed": options.fresh_seed,
                "explicitlyIsolated": True}
    if options.mode == "mechanics":
        for name, flag, extra in [
            ("morphology", "-ecology-morphology-check", []),
            ("navigation", "-ecology-navigation-check", []),
            ("navigation-memory", "-ecology-navigation-check", ["-ecology-navigation-memory"]),
            ("flight-finite", "-ecology-flight-check", ["-ecology-flight-seconds", "40"]),
            ("flight-landing", "-ecology-flight-check", ["-ecology-flight-seconds", "40", "-ecology-flight-landing-at", "25"]),
        ]:
            report = output / (name + ".json")
            data, _ = execute(executable, output, name, [flag, str(report), *extra], 180)
            if not data.get("passed"):
                raise RuntimeError(name + " reported failed mechanics")
    elif options.mode == "ecology":
        seconds = options.seconds or 4800
        name = "ecology"
        report = output / (name + ".json")
        source_flags = ["-ecology-preview-source", str(options.source.resolve())] if options.fresh_seed is None else ["-ecology-check-seed", str(options.fresh_seed)]
        data, _ = execute(executable, output, name,
                          ["-ecology-check", str(report), *source_flags,
                           "-ecology-check-seconds", str(seconds)], max(180, seconds * .5))
        world = json.loads(Path(str(report) + ".world.json").read_text())
        known, newborn_rows = observation_window(data, world)
        assessment = {"passed": bool(data.get("populationGatePassed")) and data.get("descendantsWithChildren", 0) > 0,
                      "initial": data.get("initial"), "alive": data.get("alive"), "births": data.get("births"),
                      "deaths": data.get("deaths"), "simulationSeconds": data.get("simulationSeconds"),
                      "wallSeconds": data.get("wallSeconds"), "energyError": data.get("energyError"),
                      "energyErrorDelta": data.get("energyError", 0)-data.get("initialEnergyError", 0),
                      "bodyRevisionsMatch": data.get("bodyRevisionsMatch"),
                      "livingDescendantsWithChildren": data.get("descendantsWithChildren"),
                      "newbornsRetained": len(known), "newbornsMature": sum(row.get("mature", 0) for row in newborn_rows) if newborn_rows else sum(bool(r.get("adultReached")) for r in known),
                      "newbornsBreeding": sum(row.get("breeders", 0) for row in newborn_rows) if newborn_rows else sum(r.get("children", 0) > 0 for r in known),
                      "travelLandmarks": sum(len((c.get("travelMemory") or {}).get("nodes", [])) for c in world.get("creatures", [])),
                      "travelLinks": sum(sum(int(n.get("links", 0)).bit_count() for n in (c.get("travelMemory") or {}).get("nodes", [])) // 2 for c in world.get("creatures", [])),
                      "maxPersonalLandmarks": max((len((c.get("travelMemory") or {}).get("nodes", [])) for c in world.get("creatures", [])), default=0),
                      "activePlantPlans": sum(c.get("foodPlanUntil", 0) > c.get("age", 0) and c.get("foodPlanCell", -1) >= 0 for c in world.get("creatures", [])),
                      "selection": data.get("selection"),
                      "lifeRecords": len(world.get("lifeRecords", [])),
                      "retiredLifeRecords": world.get("retiredLifeRecords", 0)}
        (output / "ecology-assessment.json").write_text(json.dumps(assessment, indent=2))
        brief = {key: value for key, value in assessment.items() if key != "selection"}
        brief["selectionCohorts"] = [{key: row.get(key) for key in ("name", "presentAtStart", "born", "mature", "breeders", "dead", "alive", "pendingMaturity")} for row in (assessment.get("selection") or {}).get("cohorts", [])]
        print(json.dumps(brief), flush=True)
        if not assessment["passed"]:
            raise RuntimeError("Ecological continuation did not pass its population and reproduction gate")
    else:
        name = "performance"
        report = output / (name + ".json")
        seconds = options.seconds or 60
        data, memory = execute(executable, output, name,
                               ["-ecology-stress", str(report), "-ecology-preview-source", str(options.source.resolve()),
                                "-ecology-stress-physics", "-ecology-stress-seconds", str(seconds)], seconds + 90, True)
        print(json.dumps({"requestedRate": data.get("requestedRate"), "actualRate": data.get("measuredRate"),
                          "maxFrameMs": data.get("maxFrameMs"), "over100ms": data.get("over100ms"),
                          "meanRssMiB": memory["meanRssMiB"], "passed": data.get("passed")}), flush=True)
        if not data.get("passed"):
            raise RuntimeError("Native window performance gate failed")
    if digest(assembly) != manifest["assemblySha256"]:
        raise RuntimeError("The player assembly changed during validation")
    manifest["passed"] = True
    (output / (options.mode + "-manifest.json")).write_text(json.dumps(manifest, indent=2))


if __name__ == "__main__":
    main()
