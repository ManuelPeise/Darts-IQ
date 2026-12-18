"""
Korrektur des Versatzes zwischen sichtbarem Ende der Stahlspitze und Eintrittsmitte (Schritt „Spitzenversatz“, 18.12.2026).

Abschaltbarer Zusatzschritt, ändert weder Erkennung noch Kalibrierung: bekommt die Spitze des Modells (Bild-Pixel) und
die Dartachse im Bild und liefert eine korrigierte Spitze. Die Modellspitze bleibt erhalten.

Geometrie
  Die Stahlspitze ist ein Zylinder mit Radius rho, Achse a (3D, zeigt von der Scheibe zum Dartkörper), der die
  Scheibe (z = 0) in der Eintrittsmitte C schneidet. Die Schnittkurve mit der Scheibe ist eine Ellipse um C:
  Halbachse rho quer zur Neigungsrichtung, rho / cos(Neigung) in Neigungsrichtung.
  Das sichtbare Ende E (Modell, Markierung) ist der Punkt dieser Ellipse, der im Bild am weitesten entgegen der
  Dartachse u liegt. Mit der lokalen Ableitung J der Abbildung Scheibe -> Bild (aus der Homographie, also abhängig
  von Kameraperspektive und Lage auf der Scheibe) ist das der Ellipsenpunkt mit maximalem (-u)·J·(X - C).
  Also: C = E - Versatz, Versatz = M M^T g / |M^T g| mit g = J^T (-u) und M = Ellipsenmatrix.

Neigung
  Aus einem Bild ist nur die Ebene bestimmbar, in der die Dartachse liegt (Kamerazentrum + Achse im Bild). Angenommen
  wird die Achse in dieser Ebene, die der Scheibennormalen am nächsten liegt (kleinste mit dem Bild verträgliche
  Neigung). Die Neigung in Blickrichtung bleibt unbekannt; sie ändert die Ellipse nur um 1/cos (10° -> 1,5 %).
"""
import math

import numpy as np


def _jacobian(board, b, h=0.5):
    """d(Bild)/d(Scheibe) an der Scheibenstelle b (mm), 2x2."""
    b = np.asarray(b, float)
    cols = []
    for k in range(2):
        e = np.zeros(2)
        e[k] = h
        cols.append((np.asarray(board.to_image(b + e), float) - np.asarray(board.to_image(b - e), float)) / (2 * h))
    return np.column_stack(cols)


def _ray(board, p):
    """Richtung des Sehstrahls durch den Bildpunkt p in Scheibenkoordinaten."""
    d = board.R.T @ np.linalg.inv(board.K) @ np.array([p[0], p[1], 1.0])
    return d / np.linalg.norm(d)


def dart_axis_3d(board, tip_img, axis_img):
    """Dartachse (3D-Einheitsvektor, zur Kamera-Seite der Scheibe) und Neigung in Grad."""
    z = np.array([0.0, 0.0, float(board.up_sign) or 1.0])
    p0 = np.asarray(tip_img, float)
    p1 = p0 + np.asarray(axis_img, float) * 50.0
    n = np.cross(_ray(board, p0), _ray(board, p1))
    n /= np.linalg.norm(n)
    a = z - (z @ n) * n
    a /= np.linalg.norm(a)
    if a @ z < 0:
        a = -a
    return a, math.degrees(math.acos(min(1.0, a @ z)))


def correct(board, tip_img, axis_img, radius_mm, iterations=3):
    """
    Korrigierte Eintrittsmitte für die sichtbare Spitze tip_img (Bild-Pixel) mit Dartachse axis_img (Bild,
    Einheitsvektor zum Dartkörper). Rückgabe: dict mit tip_img (korrigiert), board_raw, board_corr (mm),
    offset (mm-Vektor C - E), offset_mm, tilt_deg.
    """
    tip_img = np.asarray(tip_img, float)
    u = np.asarray(axis_img, float)
    u = u / np.linalg.norm(u)
    E = np.asarray(board.to_board(tip_img), float)
    a, tilt = dart_axis_3d(board, tip_img, u)
    hz = a[:2]
    if np.linalg.norm(hz) > 1e-9:
        h = hz / np.linalg.norm(hz)
    else:
        h = np.array([1.0, 0.0])
    hp = np.array([-h[1], h[0]])
    M = np.column_stack([h * radius_mm / max(math.cos(math.radians(tilt)), 1e-3), hp * radius_mm])
    C = E.copy()
    off = np.zeros(2)
    for _ in range(iterations):
        J = _jacobian(board, C)
        g = J.T @ (-u)
        mg = M.T @ g
        off = M @ mg / np.linalg.norm(mg)     # Vektor C -> sichtbares Ende
        C = E - off
    return dict(tip_img=np.asarray(board.to_image(C), float), board_raw=E, board_corr=C, offset=-off,
                offset_mm=float(np.linalg.norm(off)), tilt_deg=tilt)
