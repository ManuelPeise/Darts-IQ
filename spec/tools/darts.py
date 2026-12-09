"""Wurfkodierung nach spec/x01.md, Abschnitt "Wurfkodierung".

Referenz-Implementierung nur zum Erzeugen und Prüfen der Testfälle unter
spec/cases/. Die verbindliche Umsetzung liegt in der Engine.
"""
import re

MISS = (0, 0)
_NOTATION = re.compile(r"^(S|D|T)(\d{1,2})$")
_MULT = {"S": 1, "D": 2, "T": 3}
_PREFIX = {1: "S", 2: "D", 3: "T"}


def is_valid(segment, multiplier):
    if (segment, multiplier) == MISS:
        return True
    if 1 <= segment <= 20 and multiplier in (1, 2, 3):
        return True
    if segment == 25 and multiplier in (1, 2):
        return True
    return False


def parse(text):
    """'T20' -> (20, 3), 'D25' -> (25, 2), 'MISS' -> (0, 0).

    Prüft nur die Schreibweise. Ob der Dart gültig ist (z. B. 'T25'), prüft is_valid.
    """
    if text == "MISS":
        return MISS
    m = _NOTATION.match(text)
    if not m:
        raise ValueError(f"unbekannte Notation: {text!r}")
    return (int(m.group(2)), _MULT[m.group(1)])


def ring(dart):
    segment, multiplier = dart
    if dart == MISS:
        return "miss"
    if segment == 25:
        return "outerBull" if multiplier == 1 else "bull"
    return {1: "single", 2: "double", 3: "treble"}[multiplier]


def notation(dart):
    segment, multiplier = dart
    if dart == MISS:
        return "MISS"
    return f"{_PREFIX[multiplier]}{segment}"


def value(dart):
    return dart[0] * dart[1]


def is_double(dart):
    return dart[1] == 2


def is_treble(dart):
    return dart[1] == 3


ALL_SCORING_DARTS = [(s, m) for s in range(1, 21) for m in (1, 2, 3)] + [(25, 1), (25, 2)]
