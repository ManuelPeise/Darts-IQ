"""X01-Regeln nach spec/x01.md.

Referenz-Implementierung zum Erzeugen von spec/cases/x01.json. Sie rechnet wie
die Engine: Zustand = Replay aller Darts ab Spielbeginn, Undo = letzten Dart
entfernen und neu rechnen.
"""
from checkout_ref import best_route, can_finish
from darts import is_valid, notation, value

IN_MODES = ("straight", "double", "master")
OUT_MODES = ("straight", "double", "master")


class RuleError(Exception):
    def __init__(self, code):
        super().__init__(code)
        self.code = code


def validate_config(cfg):
    if not isinstance(cfg.get("startScore"), int) or not 2 <= cfg["startScore"] <= 1001:
        raise RuleError("INVALID_CONFIG")
    if cfg.get("inMode") not in IN_MODES or cfg.get("outMode") not in OUT_MODES:
        raise RuleError("INVALID_CONFIG")
    if not isinstance(cfg.get("participants"), int) or not 1 <= cfg["participants"] <= 8:
        raise RuleError("INVALID_CONFIG")
    if not isinstance(cfg.get("legsToWin"), int) or cfg["legsToWin"] < 1:
        raise RuleError("INVALID_CONFIG")
    sets = cfg.get("setsToWin")
    if sets is not None and (not isinstance(sets, int) or sets < 1):
        raise RuleError("INVALID_CONFIG")


def opens(dart, in_mode):
    if in_mode == "straight":
        return True
    if in_mode == "double":
        return dart[1] == 2
    return dart[1] in (2, 3)


def unfinishable(rest, out_mode):
    return out_mode in ("double", "master") and rest == 1


class X01:
    def __init__(self, cfg):
        validate_config(cfg)
        self.cfg = cfg
        n = cfg["participants"]
        self.n = n
        self.sets_enabled = cfg.get("setsToWin") is not None
        self.players = [{"rest": cfg["startScore"], "isIn": cfg["inMode"] == "straight",
                         "legsWon": 0, "setsWon": 0} for _ in range(n)]
        self.set_index = 0      # 0-basiert
        self.leg_index = 0      # 0-basiert, innerhalb des Satzes (ohne Sets: im Match)
        self.finished = False
        self.winner = None
        self._start_leg()

    # --- Ablauf -----------------------------------------------------------
    def starter(self):
        return (self.set_index + self.leg_index) % self.n

    def _start_leg(self):
        for p in self.players:
            p["rest"] = self.cfg["startScore"]
            p["isIn"] = self.cfg["inMode"] == "straight"
        self.current = self.starter()
        self._start_visit()

    def _start_visit(self):
        p = self.players[self.current]
        self.visit_darts = []
        self.visit_start = (p["rest"], p["isIn"])

    def _next_player(self):
        self.current = (self.current + 1) % self.n
        self._start_visit()

    def apply(self, dart):
        if self.finished:
            raise RuleError("GAME_FINISHED")
        if not is_valid(*dart):
            raise RuleError("INVALID_DART")
        idx = self.current
        p = self.players[idx]
        events = []
        if p["isIn"]:
            points = value(dart)
        elif opens(dart, self.cfg["inMode"]) and value(dart) > 0:
            p["isIn"] = True
            points = value(dart)
        else:
            points = 0
        new_rest = p["rest"] - points
        self.visit_darts.append(dart)
        events.append({"type": "DartScored", "participant": idx, "dart": notation(dart), "points": points})
        out = self.cfg["outMode"]
        bust = new_rest < 0 or unfinishable(new_rest, out) or (new_rest == 0 and not can_finish(dart, out))
        if bust:
            p["rest"], p["isIn"] = self.visit_start
            events.append({"type": "Bust", "participant": idx, "rest": p["rest"]})
            events.append({"type": "VisitCompleted", "participant": idx, "points": 0,
                           "darts": len(self.visit_darts), "rest": p["rest"]})
            self._next_player()
            return events
        p["rest"] = new_rest
        if new_rest == 0:
            events.append({"type": "VisitCompleted", "participant": idx,
                           "points": self.visit_start[0], "darts": len(self.visit_darts), "rest": 0})
            events += self._leg_won(idx)
            return events
        if len(self.visit_darts) == 3:
            events.append({"type": "VisitCompleted", "participant": idx,
                           "points": self.visit_start[0] - new_rest, "darts": 3, "rest": new_rest})
            self._next_player()
        return events

    def _leg_won(self, idx):
        p = self.players[idx]
        events = [{"type": "LegWon", "participant": idx, "set": self.set_index + 1, "leg": self.leg_index + 1}]
        p["legsWon"] += 1
        if p["legsWon"] < self.cfg["legsToWin"]:
            self.leg_index += 1
            self._start_leg()
            return events
        if self.sets_enabled:
            p["setsWon"] += 1
            events.append({"type": "SetWon", "participant": idx, "set": self.set_index + 1})
            if p["setsWon"] < self.cfg["setsToWin"]:
                self.set_index += 1
                self.leg_index = 0
                for q in self.players:
                    q["legsWon"] = 0
                self._start_leg()
                return events
        events.append({"type": "MatchWon", "participant": idx})
        self.finished = True
        self.winner = idx
        self.visit_darts = []
        return events

    # --- Sicht nach außen -------------------------------------------------
    def snapshot(self):
        cur = self.players[self.current]
        hint = None
        if not self.finished and cur["isIn"]:
            hint = best_route(cur["rest"], self.cfg["outMode"], 3 - len(self.visit_darts))
        return {
            "finished": self.finished,
            "winner": self.winner,
            "set": self.set_index + 1,
            "leg": self.leg_index + 1,
            "legStarter": self.starter(),
            "current": None if self.finished else self.current,
            "dartInVisit": 0 if self.finished else len(self.visit_darts),
            "participants": [dict(p) for p in self.players],
            "checkoutHint": hint,
        }


def replay(cfg, darts):
    """Rechnet den Zustand aus Konfiguration und Darts. Liefert (Spiel, Ereignisse des letzten Darts)."""
    game = X01(cfg)
    last = []
    for d in darts:
        last = game.apply(d)
    return game, last
