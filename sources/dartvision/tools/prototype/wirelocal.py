"""Prototyp: Draht direkt im Bild vor dem Wurf messen und Spitze dagegen prüfen."""
import math, os, sys
import numpy as np, cv2
HERE = os.path.dirname(os.path.abspath(__file__))
exec(open(HERE + '/refine2.py').read().split('ok_b=ok_t=0')[0])

UNC2 = float(os.environ.get('UNC2', '0.7'))
PROF = dict(ti=101.57 - 4.85, to=101.57 + 4.85, di=166 - 4.85, do=166 + 4.85)
RING_WIRES = [6.35, 15.9, PROF['ti'], PROF['to'], PROF['di'], PROF['do']]
Hinv = np.linalg.inv(G)

def gray_sampler(img):
    g = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY).astype(np.float32)
    def s(pts_mm):
        p = c.h_apply(Hinv, pts_mm).astype(np.float32)
        return cv2.remap(g, p[:, 0].reshape(-1, 1), p[:, 1].reshape(-1, 1), cv2.INTER_LINEAR).ravel()
    return s

def measure_boundary(sample, kind, val, tip_b, half_len=8.0, half_w=2.5, step=0.05):
    """Misst den Draht nahe der Spitze. Rückgabe: (Versatz der gemessenen Drahtlinie gegenüber
    der Kalibrierung in mm, Anzahl gültiger Profile). Versatz positiv = in Richtung der Normale."""
    offs = []
    ws = np.arange(-half_w, half_w + 1e-9, step)
    if kind == 'radial':
        a = val; d = np.array([math.cos(a), math.sin(a)]); n = np.array([-d[1], d[0]])
        r0 = float(tip_b @ d)
        for t in np.arange(r0 - half_len, r0 + half_len, 1.0):
            if t < 17: continue
            base = d * t
            v = sample(base + np.outer(ws, n))
            offs.append(peak(v, ws))
    else:
        R = val; a0 = math.atan2(tip_b[1], tip_b[0])
        for t in np.arange(-half_len, half_len, 1.0):
            a = a0 + t / R; d = np.array([math.cos(a), math.sin(a)])
            v = sample(np.outer(R + ws, d))
            offs.append(peak(v, ws))
    offs = [o for o in offs if o is not None]
    if len(offs) < 4: return None, len(offs)
    return float(np.median(offs)), len(offs)

def peak(v, ws, side_mm=0.8, search_mm=1.5, min_contrast=15):
    """Draht = schmale helle Linie: auf beiden Seiten (Abstand side_mm) dunkler als in der Mitte.
    Gesucht wird nur ±search_mm um die Lage aus der Kalibrierung."""
    step = ws[1] - ws[0]
    v = cv2.GaussianBlur(v.reshape(1, -1), (1, 5), 0).ravel()
    k = int(round(side_mm / step))
    h = np.full_like(v, -1e9)
    for i in range(k, len(v) - k):
        if abs(ws[i]) <= search_mm:
            h[i] = v[i] - max(v[i - k], v[i + k])
    i = int(np.argmax(h))
    if h[i] < min_contrast or h[i - 1] < -1e8 or h[i + 1] < -1e8: return None
    den = h[i - 1] - 2 * h[i] + h[i + 1]
    off = 0.5 * (h[i - 1] - h[i + 1]) / den if den != 0 else 0
    return ws[i] + off * step

def nearby_boundaries(b, maxd=3.0):
    rr = math.hypot(*b); a = math.atan2(b[1], b[0]); out = []
    for R in RING_WIRES:
        if abs(rr - R) < maxd: out.append(('ring', R, rr - R))
    if rr > 15.9:
        for i in range(20):
            wa = c.wire_angle(i)
            if math.cos(a - wa) > 0:
                dist = rr * math.sin(a - wa)
                if abs(dist) < maxd: out.append(('radial', wa, dist))
    return out

WIRE_HALF = 0.6  # halbe Drahtbreite plus Toleranz (mm)

def classify(tip, ref_img, u=None):
    b = c.h_apply(G, [tip])[0]
    sample = gray_sampler(ref_img)
    corrected = b.copy(); notes = []; min_d = 99.0
    for kind, val, dist in nearby_boundaries(b):
        off, n = measure_boundary(sample, kind, val, b)
        if off is None:
            # nicht messbar: Abstand aus der Kalibrierung, dafür mit der groben Unsicherheit bewerten
            notes.append(f'{kind} nicht messbar'); min_d = min(min_d, abs(dist) * UNC2 / UNC); continue
        true_dist = dist - off      # Abstand Spitze zur tatsächlich gemessenen Drahtlinie
        if kind == 'radial':
            nrm = np.array([-math.sin(val), math.cos(val)])
        else:
            nrm = b / np.linalg.norm(b)
        corrected = corrected - nrm * off   # Spitze relativ zur gemessenen Linie in das Modell übertragen
        min_d = min(min_d, abs(true_dist))
        notes.append(f'{kind} Versatz {off:+.2f} mm (n={n}) -> Abstand {true_dist:+.2f} mm')
    field, _ = score(c.h_apply(Hinv, [corrected])[0])
    # Spitze kann den Draht nicht durchdringen: endet sie auf/knapp hinter einem gemessenen Draht,
    # zählt das Feld, aus dem die Spitze kommt (Punkt etwas zurück entlang der Dartachse)
    if u is not None and min_d <= WIRE_HALF:
        back_img = tip + u * 4.0
        back = c.h_apply(G, [back_img])[0] - (b - corrected)
        back_field, _ = score(c.h_apply(Hinv, [back])[0])
        if back_field != field:
            notes.append(f'Spitze endet am Draht: {field} -> {back_field} (Seite der Spitze)')
            field = back_field
    return field, min_d, notes

okA = okB = 0; conf_wrong = 0; n_est = 0
for img, ref, dart, field, _ in rows:
    A = load(int(ref[4:8])); B = load(int(img[4:8]))
    barrel, tip, ext, u = detect(A, B)
    old, _ = score(tip)
    new, dmin, notes = classify(tip, A, u)
    status = 'BESTÄTIGT' if dmin >= UNC2 else 'GESCHÄTZT'
    okA += old == field; okB += new == field
    if status == 'BESTÄTIGT' and new != field: conf_wrong += 1
    n_est += status == 'GESCHÄTZT'
    print(f'{img} soll {field:4s} | vorher {old:4s} | Draht lokal {new:4s} {"OK" if new == field else "FALSCH":6s} | Abstand {dmin:4.2f} mm {status} | ' + '; '.join(notes))
print(f'richtig vorher {okA}/{len(rows)}, mit Draht lokal {okB}/{len(rows)}, GESCHÄTZT {n_est}, falsch bestätigt {conf_wrong} (Grenze {UNC2} mm)')
