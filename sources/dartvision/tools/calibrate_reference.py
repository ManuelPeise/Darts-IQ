"""
Python-Referenz der automatischen Board-Kalibrierung (Phase 2).
Dient zum Entwickeln und Prüfen auf echten Bildern; die Kotlin-Umsetzung muss dieselben Ergebnisse liefern.

Aufruf: python calibrate_reference.py <bild.jpg> [...] [--out <ordner>]
Scheibenkoordinaten in mm: Bull = Ursprung, x rechts, y oben, 20 oben.
"""
import argparse, json, math, os, sys
import cv2
import numpy as np

# --- Scheibenmaße (wie geometry/BoardDimensions.kt) ---
DOUBLE_BULL, OUTER_BULL = 6.35, 15.9
TRIPLE_IN, TRIPLE_OUT, DOUBLE_IN, DOUBLE_OUT = 99.0, 107.0, 162.0, 170.0
SECTORS = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5]
SECTOR = 2 * math.pi / 20

def wire_angle(i):  # Grenze zwischen Sektor i und i+1 (im Uhrzeigersinn)
    return math.pi / 2 - i * SECTOR - SECTOR / 2

# --- Homographie-Hilfen ---
def h_apply(H, pts):
    pts = np.asarray(pts, float)
    p = np.c_[pts, np.ones(len(pts))] @ H.T
    return p[:, :2] / p[:, 2:3]

def color_masks(img):
    hsv = cv2.cvtColor(img, cv2.COLOR_BGR2HSV)
    red = cv2.inRange(hsv, (0, 100, 60), (10, 255, 255)) | cv2.inRange(hsv, (170, 100, 60), (180, 255, 255))
    green = cv2.inRange(hsv, (40, 80, 40), (90, 255, 255))
    return red, green

# --- 1. Grobsuche auf verkleinertem Bild ---
def coarse(img):
    s = 0.25
    sm = cv2.resize(img, None, fx=s, fy=s, interpolation=cv2.INTER_AREA)
    red, green = color_masks(sm)
    band = cv2.morphologyEx(red | green, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    cs, _ = cv2.findContours(band, cv2.RETR_LIST, cv2.CHAIN_APPROX_NONE)
    ells = []
    for c in cs:
        if len(c) < 30 or cv2.contourArea(c) < 50:
            continue
        (cx, cy), (a, b), ang = cv2.fitEllipse(c)
        # Passgüte: Anteil der Konturpunkte nahe der Ellipse
        ells.append(dict(c=(cx / s, cy / s), ax=(a / s, b / s), ang=ang, area=cv2.contourArea(c) / s / s,
                         ratio=min(a, b) / max(a, b)))
    # Paare (Double innen, Triple außen) mit Größenverhältnis 162/107 und gleicher Form suchen
    best = None
    for d in ells:
        for t in ells:
            if t is d: continue
            k = max(d['ax']) / max(t['ax'])
            if abs(k - DOUBLE_IN / TRIPLE_OUT) < 0.08 and abs(d['ratio'] - t['ratio']) < 0.05 \
                    and math.dist(d['c'], t['c']) < 0.1 * max(d['ax']):
                if best is None or max(d['ax']) > max(best[0]['ax']):
                    best = (d, t)
    if best is None:
        raise RuntimeError('Ringe nicht gefunden')
    d, t = best
    # Bull: kleine Ellipse nahe der Mitte
    bulls = [e for e in ells if max(e['ax']) < 0.15 * max(d['ax']) and max(e['ax']) > 0.05 * max(d['ax'])
             and math.dist(e['c'], d['c']) < 0.2 * max(d['ax'])]
    bull = min(bulls, key=lambda e: math.dist(e['c'], d['c']))['c'] if bulls else d['c']
    return d, t, bull

def initial_h(d, bull):
    """Startwert: affine Abbildung Ellipse (Double innen) → Kreis, verschoben auf den Bull, 20 oben."""
    (a, b), ang = d['ax'], math.radians(d['ang'])
    # Ellipse: Achse a entlang Winkel ang (OpenCV-Konvention)
    ca, sa = math.cos(ang), math.sin(ang)
    # Bild → Ellipsenachsen-System → Einheitskreis → mm; y spiegeln (Bild unten = Scheibe unten)
    R = np.array([[ca, sa], [-sa, ca]])
    S = np.diag([2 * DOUBLE_IN / a, 2 * DOUBLE_IN / b])
    A = R.T @ S @ R
    A = np.diag([1, -1]) @ A
    t = -A @ np.array(bull)
    return np.array([[A[0, 0], A[0, 1], t[0]], [A[1, 0], A[1, 1], t[1]], [0, 0, 1.0]])

# --- 2. Messungen in voller Auflösung ---
def sample(mask_f, pts):
    return cv2.remap(mask_f, pts[:, 0].astype(np.float32).reshape(-1, 1), pts[:, 1].astype(np.float32).reshape(-1, 1),
                     cv2.INTER_LINEAR, borderValue=0).ravel()

def _edge(H, d, band_f, r0, sign, search):
    rs = np.arange(r0 - search, r0 + search, 0.1)
    v = sample(band_f, h_apply(H, rs[:, None] * d))
    v = cv2.GaussianBlur(v.reshape(1, -1), (1, 5), 0).ravel()
    g = np.gradient(v) * sign  # +1: Farbe beginnt nach außen, -1: endet
    i = int(np.argmax(g))
    if g[i] < 0.15 or i == 0 or i == len(g) - 1:
        return None
    den = g[i - 1] - 2 * g[i] + g[i + 1]
    off = 0.5 * (g[i - 1] - g[i + 1]) / den if den != 0 else 0
    return rs[i] + off * 0.1

def ring_observations(G, band_f, n_angles=360, search=6.0, centers=None):
    """Entlang radialer Strahlen die Farbbänder (Triple, Double) und den Outer Bull messen.

    Die Farbbänder erscheinen im Bild breiter als nach Norm (Drahtkanten, JPEG-Farbsäume).
    Deshalb wird die Bandmitte verwendet, die von einer gleichmäßigen Verbreiterung nicht verschoben wird.
    """
    H = np.linalg.inv(G)
    obs = []
    bands = [(TRIPLE_IN, TRIPLE_OUT), (DOUBLE_IN, DOUBLE_OUT)]
    for k in range(n_angles):
        a = 2 * math.pi * k / n_angles
        d = np.array([math.cos(a), math.sin(a)])
        for r_in, r_out in bands:
            e1 = _edge(H, d, band_f, r_in, +1, search)
            e2 = _edge(H, d, band_f, r_out, -1, search)
            if e1 is None or e2 is None or not (4.0 < e2 - e1 < 14.0):
                continue
            r = 0.5 * (e1 + e2)
            c = 0.5 * (r_in + r_out)
            target = centers.get(c, c) if centers else c
            obs.append(('ring', h_apply(H, [r * d])[0], target, e2 - e1, c))
        e = _edge(H, d, band_f, OUTER_BULL, -1, min(search, 4.0))
        if e is not None:
            obs.append(('bull', h_apply(H, [e * d])[0], OUTER_BULL, 0.0, OUTER_BULL))
    return obs

def wire_observations(G, gray_f, search_deg=4.0):
    """Auf Kreisen in den Single-Feldern die Hell/Dunkel-Übergänge an den Drähten suchen."""
    H = np.linalg.inv(G)
    obs = []
    radii = list(np.arange(35, 95, 6)) + list(np.arange(115, 158, 6))
    for w in range(20):
        a0 = wire_angle(w)
        # Sektor w (vor dem Draht, gegen Uhrzeigersinn) ist hell, wenn w gerade? -> Vorzeichen egal: Betrag des Gradienten
        for r in radii:
            ang = a0 + np.radians(np.arange(-search_deg, search_deg, 0.05))
            pts = np.c_[r * np.cos(ang), r * np.sin(ang)]
            v = sample(gray_f, h_apply(H, pts))
            v = cv2.GaussianBlur(v.reshape(1, -1), (1, 7), 0).ravel()
            g = np.abs(np.gradient(v))
            i = int(np.argmax(g))
            if g[i] < 0.01 or i == 0 or i == len(g) - 1:
                continue
            den = g[i - 1] - 2 * g[i] + g[i + 1]
            off = 0.5 * (g[i - 1] - g[i + 1]) / den if den != 0 else 0
            aa = ang[i] + off * math.radians(0.05)
            obs.append(('wire', h_apply(H, [[r * math.cos(aa), r * math.sin(aa)]])[0], w, 0.0, 0.0))
    return obs

def wire_rotation_offset(G, gray_f):
    """Drehversatz der Drähte (-9°..+9°) gegenüber G: Übergänge auf zwei Kreisen, auf 18° gefaltet."""
    H = np.linalg.inv(G)
    bins = 180
    hist = np.zeros(bins)
    a = 2 * np.pi * np.arange(3600) / 3600
    for r in (70.0, 135.0):
        v = sample(gray_f, h_apply(H, np.c_[r * np.cos(a), r * np.sin(a)]))
        g = np.abs(np.roll(v, -1) - np.roll(v, 1))
        folded = np.mod(a - wire_angle(0), SECTOR)
        idx = np.clip((folded / SECTOR * bins).astype(int), 0, bins - 1)
        np.add.at(hist, idx, g)
    off = (int(np.argmax(hist)) + 0.5) / bins * SECTOR
    return off - SECTOR if off >= SECTOR / 2 else off

# --- 3. Robuste Anpassung (wie geometry/BoardCalibrationFit.kt) ---
def residuals(p, kinds, imgs, vals):
    G = np.append(p, 1.0).reshape(3, 3)
    q = h_apply(G, imgs)
    r = np.empty(len(kinds))
    ring = kinds == 0
    r[ring] = np.hypot(q[ring, 0], q[ring, 1]) - vals[ring]
    wm = kinds == 1
    ang = vals[wm]
    r[wm] = -q[wm, 0] * np.sin(ang) + q[wm, 1] * np.cos(ang)
    pm = kinds == 2
    r[pm] = np.hypot(q[pm, 0], q[pm, 1])
    return r

def fit(G0, obs, bull_img, delta=1.0, iters=60):
    kinds = np.array([0 if o[0] in ('ring', 'bull') else 1 for o in obs] + [2])
    base_w = np.array([0.3 if o[0] == 'bull' else 1.0 for o in obs] + [5.0])
    imgs = np.array([o[1] for o in obs] + [bull_img], float)
    vals = np.array([o[2] if o[0] != 'wire' else wire_angle(o[2]) for o in obs] + [0.0])
    # Normalisieren
    c = imgs.mean(0); s = 1.0 / np.mean(np.linalg.norm(imgs - c, axis=1))
    N = np.array([[s, 0, -s * c[0]], [0, s, -s * c[1]], [0, 0, 1]])
    Gn = G0 @ np.linalg.inv(N); Gn = Gn / Gn[2, 2]
    p = Gn.ravel()[:8]
    nimg = h_apply(N, imgs)
    lam = 1e-3
    for _ in range(iters):
        r = residuals(p, kinds, nimg, vals)
        w = np.where(np.abs(r) <= delta, 1.0, delta / np.maximum(np.abs(r), 1e-12))
        w *= base_w
        cost = np.sum(w * r * r)
        J = np.empty((len(r), 8))
        for i in range(8):
            h = 1e-7 * max(abs(p[i]), 1e-3)
            pp, pm_ = p.copy(), p.copy(); pp[i] += h; pm_[i] -= h
            J[:, i] = (residuals(pp, kinds, nimg, vals) - residuals(pm_, kinds, nimg, vals)) / (2 * h)
        JtJ = (J * w[:, None]).T @ J; Jtr = (J * w[:, None]).T @ r
        ok = False
        for _ in range(10):
            step = np.linalg.solve(JtJ + lam * np.diag(np.maximum(np.diag(JtJ), 1e-12)), -Jtr)
            cand = p + step
            cr = residuals(cand, kinds, nimg, vals)
            if np.all(np.isfinite(cr)) and np.sum(w * cr * cr) < cost:
                p, lam, ok = cand, max(lam / 10, 1e-12), True
                break
            lam *= 10
        if not ok or np.linalg.norm(step) < 1e-12:
            break
    G = np.append(p, 1.0).reshape(3, 3) @ N
    G /= np.linalg.norm(G)
    r = residuals(np.append(p, 1.0)[:8], kinds, nimg, vals)
    return G, kinds, r

def stats(r):
    return dict(n=int(len(r)), rms=float(np.sqrt(np.mean(r ** 2))) if len(r) else 0.0,
                p95=float(np.percentile(np.abs(r), 95)) if len(r) else 0.0,
                max=float(np.max(np.abs(r))) if len(r) else 0.0)

UP_VECTORS = {'top': (0, -1), 'right': (1, 0), 'bottom': (0, 1), 'left': (-1, 0)}

def rot(phi):
    c, s = math.cos(phi), math.sin(phi)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.0]])

def orient(G, red, green, up):
    """Löst die Drehung um Vielfache von 18°: Farbreihenfolge der Doubles (20 = rot) und Richtung 'oben'."""
    H = np.linalg.inv(G)
    red_f = (red > 0).astype(np.float32); green_f = (green > 0).astype(np.float32)
    best = None
    for m in range(20):
        Gm = rot(m * SECTOR) @ G
        Hm = np.linalg.inv(Gm)
        agree = 0
        for i in range(20):
            a = math.pi / 2 - i * SECTOR
            p = h_apply(Hm, [[166 * math.cos(a), 166 * math.sin(a)]])
            rv, gv = sample(red_f, p)[0], sample(green_f, p)[0]
            is_red = rv > gv
            agree += int(is_red == (i % 2 == 0))
        c = h_apply(Hm, [[0, 0], [0, 50]])
        v = c[1] - c[0]; v /= np.linalg.norm(v)
        uv = np.array(UP_VECTORS[up] if isinstance(up, str) else up, float); uv /= np.linalg.norm(uv)
        align = float(np.dot(v, uv))
        score = (agree, align)
        if best is None or score > best[0]:
            best = (score, Gm)
    (agree, align), Gm = best
    return Gm / np.linalg.norm(Gm), agree, align

def up_from_metadata(path):
    meta = os.path.splitext(path)[0] + '.json'
    if os.path.exists(meta):
        up = json.load(open(meta)).get('upInImage')
        if up:
            return up
    return None

# mm: Suchbereich der Ringe im ersten Durchlauf, nacheinander bis zur gültigen Kalibrierung (wie BoardCalibrator.kt)
FIRST_SEARCH = (6.0, 10.0, 14.0)

def acceptable(res):
    """Wie BoardCalibration.isAcceptable in der App."""
    return (res['color_agreement'] >= 18 and res['up_alignment'] > 0.5 and res['rings']['n'] >= 300
            and res['rings']['rms'] <= 0.6 and res['wires']['n'] >= 200 and res['wires']['rms'] <= 0.8)

def calibrate(path, up='top'):
    first = None
    for search in FIRST_SEARCH:
        out = calibrate_once(path, up, search)
        if acceptable(out[-1]):
            return out
        first = first or out
    return first

def calibrate_once(path, up, first_search):
    up = up_from_metadata(path) or up
    # Rohbild in Sensor-Ausrichtung (wie ImageCapture es liefert); 'up' = Bildrichtung, in der die 20 liegt
    img = cv2.imread(path, cv2.IMREAD_IGNORE_ORIENTATION | cv2.IMREAD_COLOR)
    d, t, bull = coarse(img)
    G = initial_h(d, bull)
    red, green = color_masks(img)
    band_f = ((red | green) > 0).astype(np.float32)
    gray_f = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY).astype(np.float32) / 255.0
    bull_img = np.array(bull)
    # Scheibenprofil: Double-Bandmitte (166 mm) ist der Maßstab, die Triple-Bandmitte wird gemessen
    centers = None
    for it in range(5):
        obs = ring_observations(G, band_f, search=first_search if it == 0 else 3.0, centers=centers)
        if it > 0:
            obs += wire_observations(G, gray_f, search_deg=4.0 if it == 1 else 1.5)
        G, kinds, r = fit(G, obs, bull_img)
        bull_img = h_apply(np.linalg.inv(G), [[0, 0]])[0]
        if it == 0:
            G = rot(-wire_rotation_offset(G, gray_f)) @ G
        if it >= 1:
            q = h_apply(G, np.array([o[1] for o in obs]))
            rad = np.hypot(q[:, 0], q[:, 1])
            tri = np.array([o[0] == 'ring' and o[4] == 103.0 for o in obs])
            dbl = np.array([o[0] == 'ring' and o[4] == 166.0 for o in obs])
            # Triple relativ zum Double messen (Verhältnis), Double bleibt Maßstab
            k = 166.0 / np.median(rad[dbl])
            centers = {103.0: float(np.median(rad[tri]) * k), 166.0: 166.0}
    widths = {c: float(np.median([o[3] for o in obs if o[0] == 'ring' and o[4] == c])) for c in (103.0, 166.0)}
    G, agree, align = orient(G, red, green, up)
    isring = np.array([o[0] == 'ring' for o in obs] + [False])
    profile = dict(triple_center=centers[103.0], double_center=166.0, triple_width=widths[103.0], double_width=widths[166.0])
    coarse_res = dict(doubleCenter=list(map(float, d['c'])), axisA=float(d['ax'][0]), axisB=float(d['ax'][1]),
                      angleDeg=float(d['ang']), bull=list(map(float, bull)))
    res = dict(file=path, up=list(UP_VECTORS[up]) if isinstance(up, str) else up, coarse=coarse_res, rings=stats(r[isring]), wires=stats(r[kinds == 1]), profile=profile, color_agreement=agree, up_alignment=align,
               bull_image=[float(x) for x in bull_img], boardFromImage=G.ravel().tolist())
    return img, G, obs, kinds, r, res

def overlay(img, G, obs, kinds, r, out, profile=None):
    H = np.linalg.inv(G)
    vis = img.copy()
    radii = [DOUBLE_BULL, OUTER_BULL, TRIPLE_IN, TRIPLE_OUT, DOUBLE_IN, DOUBLE_OUT]
    if profile:
        radii = [DOUBLE_BULL, OUTER_BULL,
                 profile['triple_center'] - profile['triple_width'] / 2, profile['triple_center'] + profile['triple_width'] / 2,
                 166 - profile['double_width'] / 2, 166 + profile['double_width'] / 2]
    for rad in radii:
        a = np.linspace(0, 2 * math.pi, 720)
        p = h_apply(H, np.c_[rad * np.cos(a), rad * np.sin(a)]).astype(np.int32)
        cv2.polylines(vis, [p], True, (255, 255, 0), 1)
    for w in range(20):
        a = wire_angle(w)
        p = h_apply(H, [[OUTER_BULL * math.cos(a), OUTER_BULL * math.sin(a)], [DOUBLE_OUT * math.cos(a), DOUBLE_OUT * math.sin(a)]]).astype(int)
        cv2.line(vis, tuple(p[0]), tuple(p[1]), (255, 255, 0), 1)
    for i, s in enumerate(SECTORS):
        a = math.pi / 2 - i * SECTOR
        p = h_apply(H, [[190 * math.cos(a), 190 * math.sin(a)]])[0].astype(int)
        cv2.putText(vis, str(s), (p[0] - 25, p[1] + 15), cv2.FONT_HERSHEY_SIMPLEX, 1.4, (0, 255, 255), 3)
    for o, e in zip(obs, r[:len(obs)]):
        col = (0, 255, 0) if abs(e) < 0.5 else (0, 165, 255) if abs(e) < 1.5 else (0, 0, 255)
        cv2.circle(vis, tuple(np.round(o[1]).astype(int)), 2, col, -1)
    cv2.imwrite(out, vis)

if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('images', nargs='+')
    ap.add_argument('--out', default='calib_out')
    ap.add_argument('--up', default='top', choices=list(UP_VECTORS), help='Bildrichtung der 20 im Rohbild, falls die Metadaten kein upInImage enthalten')
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    all_res = []
    for f in a.images:
        try:
            img, G, obs, kinds, r, res = calibrate(f, a.up)
            name = os.path.splitext(os.path.basename(os.path.dirname(f)) + '_' + os.path.basename(f))[0]
            overlay(img, G, obs, kinds, r, os.path.join(a.out, name + '_overlay.jpg'), res['profile'])
            all_res.append(res)
            print(f"{name}: Ringe n={res['rings']['n']} rms={res['rings']['rms']:.2f} p95={res['rings']['p95']:.2f} mm | "
                  f"Drähte n={res['wires']['n']} rms={res['wires']['rms']:.2f} p95={res['wires']['p95']:.2f} mm | "
                  f"Farben {res['color_agreement']}/20 | Triple-Mitte {res['profile']['triple_center']:.2f} mm | Bull {res['bull_image'][0]:.0f},{res['bull_image'][1]:.0f}")
        except Exception as e:
            print(f"{f}: FEHLER {e}")
            all_res.append(dict(file=f, error=str(e)))
    json.dump(all_res, open(os.path.join(a.out, 'results.json'), 'w'), indent=2)
