"""Erzeugt die Testfälle unter spec/cases/ aus den Referenz-Implementierungen.

    python3 spec/tools/build_cases.py          # Dateien neu schreiben
    python3 spec/tools/build_cases.py --check  # nur prüfen, ob die Dateien aktuell sind

Nur Python-Standardbibliothek. Die Eingaben (Konfiguration und Würfe) der
X01-Fälle stehen in diesem Skript; die erwarteten Werte rechnet die
Referenz-Implementierung aus und asserts prüfen die wichtigsten von Hand.
"""
import json
import sys
from pathlib import Path

from checkout_ref import best_route, can_finish
from darts import ALL_SCORING_DARTS, is_valid, notation, parse, ring, value
from x01_ref import X01, RuleError, validate_config

CASES = Path(__file__).resolve().parent.parent / "cases"
RULES_VERSION = "x01/1"


# ---------------------------------------------------------------------------
# Wurfkodierung
# ---------------------------------------------------------------------------
def build_darts():
    entries = []
    raw = [(0, 0)] + [(s, m) for s in range(1, 21) for m in (1, 2, 3)] + [(25, 1), (25, 2)]
    for d in raw:
        entries.append({"notation": notation(d), "segment": d[0], "multiplier": d[1],
                        "valid": True, "value": value(d), "ring": ring(d)})
    for d in [(0, 1), (0, 2), (0, 3), (1, 0), (20, 0), (25, 0), (25, 3), (21, 1), (24, 2),
              (26, 1), (-1, 1), (20, 4), (20, -1)]:
        entries.append({"segment": d[0], "multiplier": d[1], "valid": False})
    return {"description": "Wurfkodierung Segment x Multiplier nach spec/x01.md. "
                           "Ungültige Darts weist die Engine mit INVALID_DART ab.",
            "cases": entries}


# ---------------------------------------------------------------------------
# Checkout-Wege
# ---------------------------------------------------------------------------
def build_checkout(out_mode, lo, hi):
    rows = []
    for rest in range(lo, hi + 1):
        routes = {str(k): best_route(rest, out_mode, k) for k in (1, 2, 3)}
        for k, route in routes.items():
            if route is not None:
                ds = [parse(t) for t in route]
                assert len(ds) <= int(k)
                assert sum(map(value, ds)) == rest
                assert can_finish(ds[-1], out_mode)
        rows.append({"rest": rest, "routes": routes})
    return {"description": f"Erwarteter Checkout-Weg je Rest und Zahl der verbleibenden Darts "
                           f"({out_mode}-Out) nach spec/checkout.md. null = kein Finish.",
            "outMode": out_mode, "cases": rows}


# ---------------------------------------------------------------------------
# X01
# ---------------------------------------------------------------------------
def cfg(start=501, inm="straight", outm="double", n=1, legs=1, sets=None):
    return {"startScore": start, "inMode": inm, "outMode": outm,
            "participants": n, "legsToWin": legs, "setsToWin": sets}


def run_case(case):
    """Führt die Schritte aus und hängt die Erwartung an den Fall."""
    config = case["config"]
    try:
        validate_config(config)
    except RuleError as e:
        case["expect"] = {"error": {"step": None, "code": e.code}}
        return case
    darts = []
    last_events = []
    error = None
    for i, step in enumerate(case["steps"]):
        if step == "UNDO":
            if not darts:
                error = {"step": i, "code": "NOTHING_TO_UNDO"}
                break
            darts.pop()
            last_events = []
            continue
        dart = parse(step)
        game = X01(config)
        for d in darts:
            game.apply(d)
        try:
            last_events = game.apply(dart)
        except RuleError as e:
            error = {"step": i, "code": e.code}
            break
        darts.append(dart)
    game = X01(config)
    for d in darts:
        game.apply(d)
    expect = {"state": game.snapshot(), "lastEvents": [] if error else last_events}
    if error:
        expect["error"] = error
    case["expect"] = expect
    return case


def scripted_match(config, leg_winners, finisher=("D20",), loser_visit=("MISS",) * 3):
    """Würfe für ein Match, in dem leg_winners[i] das i-te Leg gewinnt.

    Der Gewinner checkt in seiner ersten Aufnahme mit `finisher` aus (Startwert passend
    wählen), alle anderen werfen `loser_visit`.
    """
    game = X01(config)
    steps = []
    for winner in leg_winners:
        while True:
            visit = finisher if game.current == winner else loser_visit
            done = False
            for t in visit:
                ev = game.apply(parse(t))
                steps.append(t)
                if any(e["type"] == "LegWon" for e in ev):
                    done = True
                    break
            if done:
                break
    return steps


def x01_cases():
    c = []

    def add(id_, title, config, steps, **extra):
        case = {"id": id_, "title": title, "config": config, "steps": list(steps)}
        case.update(extra)
        c.append(case)

    # --- Grundablauf ------------------------------------------------------
    add("start-state", "Startzustand 501 Double-Out, zwei Spieler", cfg(n=2), [])
    add("visit-three-darts", "Aufnahme endet nach drei Darts, nächster Spieler ist dran",
        cfg(n=2), ["T20", "T20", "T20"])
    add("visit-partial", "Angefangene Aufnahme: Rest und Dart-Nummer", cfg(n=2), ["T20", "S5"])
    add("miss-counts-as-dart", "MISS zählt als geworfener Dart mit 0 Punkten",
        cfg(n=2), ["MISS", "MISS", "MISS"])
    add("solo-nine-darter", "501 allein, Neun-Darter T20x6 T20 T19 D12",
        cfg(), ["T20"] * 6 + ["T20", "T19", "D12"])
    full_501 = ["T20", "T20", "T20", "S20", "S5", "S1",
                "T20", "T19", "S20", "T20", "S20", "S20",
                "T20", "T20", "T20", "S20", "S20", "S20",
                "S3",
                "T20", "T20", "T20",
                "S2", "D1"]
    add("full-501-two-players",
        "501 Double-Out zu zweit bis zum Matchgewinn, mit Bust bei Rest 1",
        cfg(n=2), full_501)

    # --- In-/Out-Kombinationen -------------------------------------------
    # Startwert 60. Erste Aufnahme S20, D10, S10: S20 öffnet nur bei Straight-In, D10 öffnet
    # Double- und Master-In. Rest danach: Straight-In 10, sonst 30. Zweite Aufnahme: MISS,
    # dann ein im Out-Modus gültiges Finish.
    for inm in ("straight", "double", "master"):
        for outm in ("straight", "double", "master"):
            steps = ["S20", "D10", "S10", "MISS"]
            if inm == "straight":
                steps += {"straight": ["S10"], "double": ["D5"], "master": ["D5"]}[outm]
            else:
                steps += {"straight": ["S20", "S10"], "double": ["D15"], "master": ["T10"]}[outm]
            add(f"inout-{inm}-{outm}", f"{inm.capitalize()}-In / {outm.capitalize()}-Out: "
                f"Öffnen und Finish", cfg(start=60, inm=inm, outm=outm), steps)

    add("double-in-not-open-until-double", "Double-In: Single, Triple und Bull-Single öffnen nicht",
        cfg(inm="double"), ["S20", "T20", "S25", "MISS", "T19", "S1"])
    add("double-in-bull-opens", "Double-In: Bull (D25) öffnet und zählt 50", cfg(inm="double"), ["S20", "D25"])
    add("master-in-treble-opens", "Master-In: Triple öffnet und zählt voll", cfg(inm="master"), ["S20", "T20", "S20"])
    add("master-in-single-does-not-open", "Master-In: Single und Outer Bull öffnen nicht",
        cfg(inm="master"), ["S20", "S25", "S19"])
    add("double-in-remaining-darts-count", "Double-In: nach dem Öffnen zählen alle weiteren Darts",
        cfg(inm="double"), ["MISS", "D20", "S1", "S20", "T5", "S5"])
    add("double-in-checkout-hint-only-when-in", "Double-In: kein Checkout-Hinweis, solange nicht geöffnet",
        cfg(start=40, inm="double"), ["S20"])
    add("double-in-open-and-finish", "Double-In/Double-Out: D20 öffnet und finisht 40 mit einem Dart",
        cfg(start=40, inm="double"), ["D20"])
    add("double-in-bust-reverts-open", "Double-In: Bust macht auch das Öffnen in derselben Aufnahme ungültig",
        cfg(start=40, inm="double", n=2), ["D10", "T20"])

    # --- Bust-Varianten ---------------------------------------------------
    add("bust-below-zero", "Bust: Rest unter 0, Rest vom Aufnahmebeginn gilt",
        cfg(start=40, n=2), ["S20", "T20"])
    add("bust-rest-one-double-out", "Bust: Rest 1 bei Double-Out", cfg(start=40, n=2), ["S19", "S20"])
    add("bust-rest-one-master-out", "Bust: Rest 1 bei Master-Out", cfg(start=40, outm="master", n=2), ["S19", "S20"])
    add("no-bust-rest-one-straight-out", "Kein Bust: Rest 1 bei Straight-Out", cfg(start=40, outm="straight", n=2), ["S19", "S20"])
    add("bust-zero-on-single-double-out", "Bust: Rest 0 mit Single bei Double-Out", cfg(start=40, n=2), ["S20", "S20"])
    add("bust-zero-on-treble-double-out", "Bust: Rest 0 mit Triple bei Double-Out", cfg(start=60, n=2), ["T20"])
    add("checkout-treble-master-out", "Checkout mit Triple bei Master-Out", cfg(start=60, outm="master", n=2), ["T20"])
    add("bust-zero-on-outer-bull-double-out", "Bust: Rest 0 mit Outer Bull (S25) bei Double-Out",
        cfg(start=25, n=2), ["S25"])
    add("checkout-single-straight-out", "Checkout mit Single bei Straight-Out", cfg(start=41, outm="straight"), ["S20", "S1", "S20"])
    add("bust-first-dart", "Bust mit dem ersten Dart der Aufnahme", cfg(start=50, n=2), ["T20"])
    add("bust-second-dart", "Bust mit dem zweiten Dart der Aufnahme", cfg(start=50, n=2), ["S20", "T20"])
    add("bust-third-dart", "Bust mit dem dritten Dart, ganze Aufnahme zählt nicht", cfg(start=50, n=2), ["S20", "S20", "S20"])
    add("bust-ends-visit-early", "Nach Bust ist sofort der nächste Spieler dran", cfg(start=50, n=2), ["T20", "S20"])
    add("bust-keeps-previous-visits", "Bust nimmt nur die laufende Aufnahme zurück",
        cfg(start=101, n=1), ["T20", "S1", "MISS", "S20", "S20"])

    # --- Checkout mit 1-3 Darts ------------------------------------------
    add("checkout-one-dart", "Checkout mit einem Dart (D25)", cfg(start=50, n=2), ["D25"])
    add("checkout-two-darts", "Checkout mit zwei Darts", cfg(start=100, n=2), ["T20", "D20"])
    add("checkout-three-darts", "Checkout mit drei Darts (170)", cfg(start=170, n=2), ["T20", "T20", "D25"])
    add("checkout-on-second-visit", "Checkout in der zweiten Aufnahme", cfg(start=101, n=2),
        ["T20", "S1", "MISS", "S20", "S20", "S20", "D20"])
    add("checkout-hint-follows-darts-left", "Checkout-Hinweis berücksichtigt die verbleibenden Darts",
        cfg(start=161), ["S20"])
    add("checkout-hint-none-above-170", "Kein Checkout-Hinweis über 170 bei Double-Out", cfg(start=171), [])

    # --- First to N Legs und Anwurf --------------------------------------
    for n_legs in (3, 5, 7, 13):
        winners = [i % 2 for i in range(2 * n_legs - 2)] + [0]
        config = cfg(start=40, n=2, legs=n_legs)
        add(f"first-to-{n_legs}", f"First to {n_legs} Legs zu zweit, Legs wechseln ab, Spieler 1 gewinnt "
            f"{n_legs}:{n_legs - 1}", config, scripted_match(config, winners))
    config = cfg(start=40, n=2, legs=3)
    add("throw-order-rotates-per-leg", "Anwurf wechselt je Leg: Leg 2 beginnt Spieler 2",
        config, scripted_match(config, [0]))
    add("throw-order-rotates-regardless-of-winner", "Anwurf wechselt unabhängig vom Leg-Gewinner",
        config, scripted_match(config, [0, 0]))
    config = cfg(start=40, n=3, legs=3)
    add("throw-order-three-players", "Drei Spieler: Anwurf rotiert 1, 2, 3, 1",
        config, scripted_match(config, [2, 2, 1]))
    config = cfg(start=40, n=8, legs=1)
    add("eight-players", "Acht Spieler, Spieler 8 checkt in seiner ersten Aufnahme",
        config, scripted_match(config, [7]))
    config = cfg(start=40, n=4, legs=2)
    add("leg-ends-for-all", "Mehrere Spieler: Leg endet beim ersten Checkout, alle starten neu",
        config, scripted_match(config, [1]) + ["S20"])

    # --- Sets -------------------------------------------------------------
    config = cfg(start=40, n=2, legs=3, sets=2)
    add("sets-first-to-2-sets", "Sets: First to 2 Sätze à First to 3 Legs, Spieler 2 gewinnt 2:1 "
        "(Sätze 3:1, 1:3, 2:3)", config, scripted_match(config, [0, 1, 0, 0, 1, 1, 0, 1, 0, 1, 1, 0, 1]))
    add("sets-throw-order", "Sets: Satz 2 beginnt Spieler 2",
        config, scripted_match(config, [0, 0, 0]))
    add("sets-throw-order-within-set", "Sets: im Satz wechselt der Anwurf je Leg (Satz 2, Leg 2 beginnt Spieler 1)",
        config, scripted_match(config, [0, 0, 0, 1]))
    add("sets-legs-reset", "Sets: Legs je Satz beginnen nach dem Satzgewinn wieder bei 0",
        config, scripted_match(config, [0, 1, 0, 0]))
    config = cfg(start=40, n=3, legs=2, sets=2)
    add("sets-three-players", "Sets mit drei Spielern: Satz 2 beginnt Spieler 2",
        config, scripted_match(config, [2, 2, 0, 1]))

    # --- Undo -------------------------------------------------------------
    add("undo-mid-visit", "Undo in der Aufnahme nimmt nur den letzten Dart zurück",
        cfg(n=2), ["T20", "T20", "UNDO"])
    add("undo-to-start", "Undo bis zum Spielbeginn", cfg(n=2), ["T20", "UNDO"])
    add("undo-nothing", "Undo ohne Darts liefert NOTHING_TO_UNDO", cfg(n=2), ["UNDO"])
    add("undo-after-visit", "Undo nach abgeschlossener Aufnahme öffnet sie wieder",
        cfg(n=2), ["T20", "T20", "T20", "UNDO"])
    add("undo-bust", "Undo des Bust-Darts stellt die Aufnahme vor dem Bust her",
        cfg(start=50, n=2), ["S20", "T20", "UNDO"])
    add("undo-double-in-open", "Undo des öffnenden Doppels schließt wieder", cfg(inm="double"), ["S20", "D20", "UNDO"])
    config = cfg(start=40, n=2, legs=3)
    add("undo-leg-win", "Undo nach Leg-Gewinn stellt das alte Leg wieder her",
        config, scripted_match(config, [0]) + ["UNDO"])
    add("undo-match-win", "Undo nach dem Siegwurf öffnet das Match wieder",
        cfg(n=2), full_501 + ["UNDO"])
    config = cfg(start=40, n=2, legs=2, sets=2)
    add("undo-set-win", "Undo nach Satzgewinn stellt den alten Satz wieder her",
        config, scripted_match(config, [0, 0]) + ["UNDO"])
    add("undo-and-redo", "Undo und erneuter Wurf ergeben denselben Zustand wie ohne Undo",
        cfg(n=2), ["T20", "S1", "UNDO", "T20", "T20"])

    # --- Fehler -----------------------------------------------------------
    config = cfg(start=40, n=2)
    add("error-dart-after-match", "Dart nach Matchende liefert GAME_FINISHED", config, ["D20", "S20"])
    add("error-invalid-dart-treble-bull", "T25 ist kein gültiger Dart", cfg(n=2), ["S20", "T25"])
    add("error-invalid-dart-segment-21", "Segment 21 ist kein gültiger Dart", cfg(n=2), ["S21"])
    add("error-config-start-too-low", "Startwert 1 ist ungültig", cfg(start=1), [])
    add("error-config-start-too-high", "Startwert 1002 ist ungültig", cfg(start=1002), [])
    add("error-config-no-participants", "Kein Teilnehmer ist ungültig", cfg(n=0), [])
    add("error-config-nine-participants", "Neun Teilnehmer sind ungültig", cfg(n=9), [])
    add("error-config-zero-legs", "First to 0 Legs ist ungültig", cfg(legs=0), [])
    add("error-config-zero-sets", "First to 0 Sätze ist ungültig", cfg(sets=0), [])
    add("config-free-start", "Freier Startwert 1001", cfg(start=1001), ["T20"])
    add("config-301", "301 Double-In Double-Out", cfg(start=301, inm="double"), ["D20", "T20", "T20"])

    return [run_case(case) for case in c]


def hand_checks(cases):
    """Unabhängig von Hand gerechnete Erwartungen für die wichtigsten Fälle."""
    by = {c["id"]: c["expect"] for c in cases}

    def st(i):
        return by[i]["state"]

    s = st("full-501-two-players")
    assert s["finished"] and s["winner"] == 0 and s["participants"][0]["rest"] == 0
    assert s["participants"][1]["rest"] == 135
    s = st("undo-match-win")
    assert not s["finished"] and s["current"] == 0 and s["dartInVisit"] == 1
    assert s["participants"][0]["rest"] == 2 and s["checkoutHint"] == ["D1"]
    s = st("solo-nine-darter")
    assert s["finished"] and s["winner"] == 0
    s = st("bust-rest-one-double-out")
    assert s["participants"][0]["rest"] == 40 and s["current"] == 1
    s = st("no-bust-rest-one-straight-out")
    assert s["participants"][0]["rest"] == 1 and s["current"] == 0 and s["dartInVisit"] == 2
    s = st("double-in-bust-reverts-open")
    assert s["participants"][0]["isIn"] is False and s["participants"][0]["rest"] == 40
    s = st("double-in-not-open-until-double")
    assert s["participants"][0]["rest"] == 501 and not s["participants"][0]["isIn"]
    s = st("double-in-remaining-darts-count")
    # MISS, D20 (öffnet, 461), S1 (460) | S20 (440), T5 (425), S5 (420)
    assert s["participants"][0]["rest"] == 420
    s = st("sets-throw-order")
    assert s["set"] == 2 and s["leg"] == 1 and s["legStarter"] == 1
    assert [p["setsWon"] for p in s["participants"]] == [1, 0]
    assert [p["legsWon"] for p in s["participants"]] == [0, 0]
    s = st("sets-throw-order-within-set")
    assert s["set"] == 2 and s["leg"] == 2 and s["legStarter"] == 0 and s["current"] == 0
    assert [p["legsWon"] for p in s["participants"]] == [0, 1]
    s = st("sets-first-to-2-sets")
    assert s["finished"] and s["winner"] == 1
    assert [p["setsWon"] for p in s["participants"]] == [1, 2]
    assert [p["legsWon"] for p in s["participants"]] == [2, 3]
    s = st("throw-order-three-players")
    assert s["finished"] is False and s["leg"] == 4 and s["legStarter"] == 0
    s = st("checkout-hint-follows-darts-left")
    # 161 - 20 = 141 mit zwei Darts: kein Finish (max. 110 mit zwei Darts bei Double-Out)
    assert s["participants"][0]["rest"] == 141 and s["checkoutHint"] is None
    for n_legs in (3, 5, 7, 13):
        s = st(f"first-to-{n_legs}")
        assert s["finished"] and s["winner"] == 0
        assert [p["legsWon"] for p in s["participants"]] == [n_legs, n_legs - 1]
    assert by["undo-nothing"]["error"] == {"step": 0, "code": "NOTHING_TO_UNDO"}
    assert by["error-dart-after-match"]["error"]["code"] == "GAME_FINISHED"
    assert by["error-invalid-dart-treble-bull"]["error"] == {"step": 1, "code": "INVALID_DART"}
    assert st("undo-and-redo") == X01_state(cfg(n=2), ["T20", "T20", "T20"])


def X01_state(config, steps):
    g = X01(config)
    for t in steps:
        g.apply(parse(t))
    return g.snapshot()


def build_all():
    cases = x01_cases()
    hand_checks(cases)
    files = {
        "darts.json": build_darts(),
        "checkout-double-out.json": build_checkout("double", 2, 170),
        "checkout-master-out.json": build_checkout("master", 2, 180),
        "checkout-straight-out.json": build_checkout("straight", 1, 180),
        "x01.json": {"description": "X01-Referenzfälle nach spec/x01.md. Schritte: Dart-Notation oder UNDO. "
                                    "Erwartet: Zustand nach allen Schritten und Ereignisse des letzten Darts.",
                     "rulesVersion": RULES_VERSION, "cases": cases},
    }
    return {name: json.dumps(data, ensure_ascii=False, indent=2) + "\n" for name, data in files.items()}


def main():
    out = build_all()
    if "--check" in sys.argv:
        stale = [n for n, t in out.items() if not (CASES / n).exists() or (CASES / n).read_text("utf-8") != t]
        if stale:
            print("Veraltet:", ", ".join(stale))
            sys.exit(1)
        print("spec/cases ist aktuell.")
        return
    CASES.mkdir(exist_ok=True)
    for name, text in out.items():
        (CASES / name).write_text(text, "utf-8")
        print("geschrieben:", name)


if __name__ == "__main__":
    main()
