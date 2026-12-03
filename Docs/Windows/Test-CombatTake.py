"""Check the poses and weapon state sampled by a native Windows -combat-take session."""
import argparse
import csv
import json
import math
from pathlib import Path


def excursion(rows, joint):
    rotations = [[float(row[joint + axis]) for axis in "XYZW"] for row in rows]
    rotations = [[x / math.sqrt(sum(y*y for y in q)) for x in q] for q in rotations]
    closest = min(abs(sum(x*y for x, y in zip(a, b))) for a in rotations for b in rotations)
    return round(math.degrees(2 * math.acos(min(1, closest))), 1)


def verify(directory):
    with (directory / "motion.csv").open(newline="") as stream:
        rows = list(csv.DictReader(stream))
    if len(rows) != 272 or [int(row["frame"]) for row in rows] != list(range(272)):
        raise ValueError(f"{directory}: incomplete take")
    for view in ("play", "detail"):
        if any(not (directory / f"{view}-{i:04}.jpg").is_file() for i in range(len(rows))):
            raise ValueError(f"{directory}: missing {view} frames")
    phases = {phase: [row for row in rows if row["phase"] == phase] for phase in dict.fromkeys(row["phase"] for row in rows)}
    angles = {phase: {joint: excursion(samples, joint) for joint in ("thigh", "shin", "arm", "chest")}
              for phase, samples in phases.items()}
    checks = {phase: max(angles[phase]["thigh"], angles[phase]["shin"]) >= minimum
              for phase, minimum in (("walk", 10), ("run", 25), ("dodge", 15))}
    if "fire" in phases:
        mag = int(rows[0]["ammo"])
        shots = phases["fire"]
        reload = phases["reload"]
        firing = min(int(row["ammo"]) for row in shots)
        loading = [row for row in reload if row["reloading"] == "1"]
        checks.update({
            "moving_legs_while_aiming": angles["aim-strafe"]["shin"] >= 10 and
                sum(row["aiming"] == "1" for row in phases["aim-strafe"]) >= 20,
            "recoil": angles["fire"]["arm"] >= 6,
            "reload_gesture": angles["reload"]["arm"] >= 12,
            "three_trigger_pulls": mag - firing >= 3,
            "reload_state": len(loading) >= 12 and
                all(int(row["ammo"]) == firing for row in loading) and int(rows[-1]["ammo"]) == mag,
        })
    else:
        checks["melee_swing"] = angles["melee"]["arm"] >= 15
    if "coreHP" in rows[0] and any(float(row["coilHP"]) > 0 for row in rows):
        attacks = rows[133:]
        health = lambda row: float(row["coreHP"]) + float(row["coilHP"])
        checks["raid_target_lost_health"] = min(map(health, attacks)) < health(rows[132])
        checks["confirmed_player_hit"] = (any(row["lastHit"] in ("WeakPoint", "Enemy") for row in attacks)
                                         if "fire" in phases else any(row["playerProvoked"] == "1" for row in attacks))
    return {"take": directory.name, "frames": len(rows), "degrees": angles, "checks": checks}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directories", type=Path, nargs="+")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    report = [verify(directory) for directory in args.directories]
    args.output.write_text(json.dumps(report, indent=2), encoding="utf-8")
    for item in report:
        print(item["take"], item["checks"])
    raise SystemExit(any(not all(item["checks"].values()) for item in report))
