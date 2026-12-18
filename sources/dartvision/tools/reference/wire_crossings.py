"""
Referenzpunkte der Kalibrierung (Schritt A2): Kreuzungen der Ringdrähte mit den Sektordrähten.

Für jede Kreuzung (20 Sektordrähte × Triple innen/außen, Double innen/außen = 80 Punkte) wird im Kalibrierfoto
(leere Scheibe) gemessen, wo der Ringdraht und der Sektordraht tatsächlich liegen, jeweils 2–6 mm neben der
Kreuzung (die Kreuzung selbst ist im Bild verwaschen). Abweichung gegenüber der Kalibrierung in mm:
  radial      Ringdraht weiter außen (+) / innen (−) als von der Kalibrierung erwartet
  tangential  Sektordraht im Uhrzeigersinn verschoben (+) / dagegen (−)

Was das misst und was nicht:
  - misst, wie gut die Kalibrierung (Homographie, ohne Verzeichnung) die Scheibe lokal beschreibt, unabhängig von
    der Spitzen-KI. Systematische Muster (z. B. radial wachsend zum Bildrand) deuten auf Linsenverzeichnung.
  - misst NICHT den absoluten Maßstab: die Kalibrierung setzt die Double-Bandmitte auf 166 mm. Ob das stimmt,
    zeigt nur die Messung mit dem Messschieber (tools/reference/README.md).
  - Die Kalibrierung hat dieselben Drähte zum Anpassen verwendet; die Abweichungen sind also Restfehler der
    Anpassung, keine völlig unabhängige Wahrheit.

Aufruf (aus sources/dartvision):
  python tools/reference/wire_crossings.py DartVision/20261217-101434/calib_0001.jpg [weitere Kalibrierfotos …]
  python tools/reference/wire_crossings.py --tests        # letztes Kalibrierfoto jeder Prüfsitzung
Ausgabe: prev/reference/wire_crossings/<sitzung>_<foto>.csv und Zusammenfassung auf der Konsole.
"""
import argparse, glob, math, os, sys

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
sys.path.insert(0, TOOLS)
import calibrate_reference as cal  # noqa: E402

OUT = os.path.join(ROOT, 'prev', 'reference', 'wire_crossings')
OFFSETS_MM = (2.0, 3.0, 4.0, 5.0, 6.0)   # Abstand der Messprofile zur Kreuzung, beidseitig
SEARCH_MM = 1.5                          # Suche um die erwartete Drahtlage (wie ThrowClassifier)
WIRE_CONTRAST = 15.0


def sampler(gray, H):
    """Bilinear abtasten an Scheibenpunkten (mm) über imageFromBoard H."""
    def f(pts_mm):
        q = cal.h_apply(H, np.asarray(pts_mm, float))
        mx = q[:, 0].astype(np.float32).reshape(1, -1)
        my = q[:, 1].astype(np.float32).reshape(1, -1)
        return cv2.remap(gray, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)[0].astype(float)
    return f


def peak(raw, ws):
    """Draht = schmale helle Linie, beidseitig (±0,8 mm) dunkler (wie ThrowClassifier.peak), Subpixel parabolisch."""
    k5 = np.array([0.0625, 0.25, 0.375, 0.25, 0.0625])
    v = np.convolve(np.pad(raw, 2, mode='reflect'), k5, mode='valid')
    step = ws[1] - ws[0]
    k = int(round(0.8 / step))
    hh = np.full(v.size, -1e9)
    for i in range(k, v.size - k):
        if abs(ws[i]) <= SEARCH_MM:
            hh[i] = v[i] - max(v[i - k], v[i + k])
    b = int(np.argmax(hh))
    if hh[b] < WIRE_CONTRAST or b in (0, v.size - 1) or hh[b - 1] < -1e8 or hh[b + 1] < -1e8:
        return None
    den = hh[b - 1] - 2 * hh[b] + hh[b + 1]
    off = 0.5 * (hh[b - 1] - hh[b + 1]) / den if den != 0 else 0.0
    return ws[b] + off * step


def measure(path):
    _, G, _, _, _, res = cal.calibrate(path)
    H = np.linalg.inv(G)
    img = cv2.imread(path, cv2.IMREAD_IGNORE_ORIENTATION | cv2.IMREAD_COLOR)
    gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY).astype(np.float32)
    smp = sampler(gray, H)
    p = res['profile']
    rings = {'triple_innen': p['triple_center'] - p['triple_width'] / 2,
             'triple_aussen': p['triple_center'] + p['triple_width'] / 2,
             'double_innen': p['double_center'] - p['double_width'] / 2,
             'double_aussen': p['double_center'] + p['double_width'] / 2}
    ws = np.arange(-2.5, 2.5001, 0.05)
    rows = []
    for i in range(20):
        wa = cal.wire_angle(i)
        d = np.array([math.cos(wa), math.sin(wa)])
        nrm = np.array([-d[1], d[0]])
        for rname, R in rings.items():
            # Ringdraht: radiale Profile bei Winkeln neben der Kreuzung (Bogenlänge OFFSETS_MM)
            r_offs = []
            for s in OFFSETS_MM:
                for sign in (-1, 1):
                    a = wa + sign * s / R
                    u = np.array([math.cos(a), math.sin(a)])
                    o = peak(smp(np.outer(R + ws, u)), ws)
                    if o is not None:
                        r_offs.append(o)
            # Sektordraht: Querprofile bei Radien neben der Kreuzung
            t_offs = []
            for s in OFFSETS_MM:
                for sign in (-1, 1):
                    c = d * (R + sign * s)
                    o = peak(smp(c[None, :] + np.outer(ws, nrm)), ws)
                    if o is not None:
                        t_offs.append(o)
            img_pt = cal.h_apply(H, [d * R])[0]
            rows.append(dict(wire=i, ring=rname, radius_mm=R, angle_deg=math.degrees(wa),
                             img_x=img_pt[0], img_y=img_pt[1],
                             radial_mm=float(np.median(r_offs)) if len(r_offs) >= 4 else None,
                             radial_spread_mm=float(np.std(r_offs)) if len(r_offs) >= 4 else None,
                             # nrm zeigt gegen den Uhrzeigersinn der Bildanzeige nicht garantiert: Vorzeichen konsistent
                             # je Draht, für die Bewertung zählt der Betrag und das Muster
                             tangential_mm=float(np.median(t_offs)) if len(t_offs) >= 4 else None,
                             tangential_spread_mm=float(np.std(t_offs)) if len(t_offs) >= 4 else None))
    return res, rows, img.shape[1], img.shape[0]


def summarize(name, res, rows, w, h):
    rad = np.array([r['radial_mm'] for r in rows if r['radial_mm'] is not None])
    tan = np.array([r['tangential_mm'] for r in rows if r['tangential_mm'] is not None])
    both = [r for r in rows if r['radial_mm'] is not None and r['tangential_mm'] is not None]
    tot = np.array([math.hypot(r['radial_mm'], r['tangential_mm']) for r in both])
    print(f"\n{name}: Kalibrierung Ringe {res['rings']['rms']:.2f} mm, Drähte {res['wires']['rms']:.2f} mm")
    print(f"  Kreuzungen gemessen: {len(both)}/{len(rows)} (radial {len(rad)}, tangential {len(tan)})")
    if len(tot):
        print(f"  Abstand Kreuzung gemessen–Kalibrierung: Median {np.median(tot):.2f} mm, P90 {np.percentile(tot, 90):.2f} mm, "
              f"Maximum {tot.max():.2f} mm, RMS {math.sqrt(np.mean(tot ** 2)):.2f} mm")
    if len(rad):
        print(f"  radial: Versatz (Median) {np.median(rad):+.2f} mm, RMS {math.sqrt(np.mean(rad ** 2)):.2f} mm")
        for rn in ('triple_innen', 'triple_aussen', 'double_innen', 'double_aussen'):
            v = [r['radial_mm'] for r in rows if r['ring'] == rn and r['radial_mm'] is not None]
            if v:
                print(f"    {rn:14s} Median {np.median(v):+.2f} mm (n={len(v)})")
    if len(both) >= 8:
        # Hinweis auf Verzeichnung: hängt der Betrag vom Abstand zur Bildmitte ab?
        dist = np.array([math.hypot(r['img_x'] - w / 2, r['img_y'] - h / 2) for r in both])
        cc = np.corrcoef(dist, tot)[0, 1]
        print(f"  Zusammenhang Fehlerbetrag ↔ Abstand zur Bildmitte: r = {cc:+.2f} "
              f"({'Hinweis auf Verzeichnung' if cc > 0.4 else 'kein deutlicher Zusammenhang'})")
    return dict(n=len(both), median=float(np.median(tot)) if len(tot) else None)


def write_csv(path, rows):
    keys = list(rows[0].keys())
    with open(path, 'w', encoding='utf-8', newline='') as f:
        f.write(';'.join(keys) + '\r\n')
        for r in rows:
            f.write(';'.join('' if r[k] is None else (f'{r[k]:.4f}' if isinstance(r[k], float) else str(r[k])) for k in keys) + '\r\n')


def test_calibs():
    sys.path.insert(0, TOOLS)
    import compare_pipeline as cp
    out = []
    for s, _, _, _ in cp.test_sessions():
        c = sorted(glob.glob(os.path.join(ROOT, 'DartVision', s, 'calib_*.jpg')))
        if c:
            out.append(c[-1])
    return out


def main():
    ap = argparse.ArgumentParser(description='Kalibrierung an den Drahtkreuzungen prüfen')
    ap.add_argument('images', nargs='*')
    ap.add_argument('--tests', action='store_true', help='letztes Kalibrierfoto jeder Prüfsitzung')
    a = ap.parse_args()
    paths = list(a.images) + (test_calibs() if a.tests else [])
    if not paths:
        ap.error('Kalibrierfoto(s) angeben oder --tests')
    os.makedirs(OUT, exist_ok=True)
    for path in paths:
        name = f"{os.path.basename(os.path.dirname(path))}_{os.path.splitext(os.path.basename(path))[0]}"
        res, rows, w, h = measure(path)
        write_csv(os.path.join(OUT, name + '.csv'), rows)
        summarize(name, res, rows, w, h)
    print(f'\nEinzelwerte: {OUT}')


if __name__ == '__main__':
    main()
