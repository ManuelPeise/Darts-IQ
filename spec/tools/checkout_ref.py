"""Checkout-Wege nach spec/checkout.md.

Referenz-Implementierung zum Erzeugen von spec/cases/checkout-*.json.
"""
import itertools

from darts import ALL_SCORING_DARTS, notation, value

# Rangfolge der Ziel-Doppel (Index 0 = bestes Doppel). 25 steht für Bull (D25).
DOUBLE_RANK = [20, 16, 8, 18, 12, 10, 4, 14, 6, 2, 19, 17, 15, 13, 11, 9, 7, 5, 3, 1, 25]


def can_finish(dart, out_mode):
    if out_mode == "straight":
        return value(dart) > 0
    if out_mode == "double":
        return dart[1] == 2
    if out_mode == "master":
        return dart[1] in (2, 3)
    raise ValueError(out_mode)


def setup_cost(dart):
    """Kosten eines Darts, der nicht der letzte ist (bzw. jedes Darts bei Straight-Out)."""
    segment, multiplier = dart
    if segment == 25:
        return 220 if multiplier == 1 else 240
    if multiplier == 3:
        return 10 * (20 - segment)          # T20 0 ... T1 190
    if multiplier == 1:
        return 80 + (20 - segment)          # S20 80 ... S1 99
    return 400 + 10 * (20 - segment)        # Doppel als Vorbereitung: D20 400 ... D1 590


def finish_cost(dart, out_mode):
    """Kosten des letzten Darts bei Double- und Master-Out."""
    segment, multiplier = dart
    if multiplier == 2:
        return 30 * DOUBLE_RANK.index(segment)       # D20 0 ... D25 600
    if multiplier == 3 and out_mode == "master":
        return 630 + 30 * (20 - segment)             # T20 630 ... T1 1200
    raise ValueError(dart)


def _order_key(dart):
    return (setup_cost(dart), -value(dart))


def best_route(rest, out_mode, darts_available=3):
    """Bester Weg als Liste von Notationen oder None ("kein Finish")."""
    for k in range(1, darts_available + 1):
        best = None
        if out_mode == "straight":
            for combo in itertools.combinations_with_replacement(ALL_SCORING_DARTS, k):
                if sum(map(value, combo)) != rest:
                    continue
                route = sorted(combo, key=_order_key)
                key = (sum(map(setup_cost, route)), [_order_key(d) for d in route])
                if best is None or key < best[0]:
                    best = (key, route)
        else:
            for setup in itertools.combinations_with_replacement(ALL_SCORING_DARTS, k - 1):
                remaining = rest - sum(map(value, setup))
                if remaining < 2:
                    continue
                for last in ALL_SCORING_DARTS:
                    if value(last) != remaining or not can_finish(last, out_mode):
                        continue
                    setup_sorted = sorted(setup, key=_order_key)
                    total = finish_cost(last, out_mode) + sum(map(setup_cost, setup_sorted))
                    key = (total, [_order_key(d) for d in setup_sorted])
                    if best is None or key < best[0]:
                        best = (key, setup_sorted + [last])
        if best is not None:
            return [notation(d) for d in best[1]]
    return None
