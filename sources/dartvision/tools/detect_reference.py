"""
Python-Referenz der Dart-Erkennung (Phase 3). Grundlage für die Kotlin-Umsetzung.

Aufruf:
  python detect_reference.py <sitzungsordner> [--gt <groundtruth.csv>] [--calib calib_0006.jpg] [--out <ordner>]

Ablauf je Wurf (Bild vorher → Bild nachher):
  1. Differenzbild, auf die Scheibe begrenzt
  2. Dartachse aus der Kamerapose (Kalibrierung + Brennweite aus EXIF): Richtung, in die ein Dart im Bild
     von der Scheibe absteht; Spitze = Ende entgegen dieser Richtung (Barrel-Ende)
  3. Feinsuche entlang der Achse: schmale Linie im Differenzbild (Stahlspitze), quer nachgeführt;
     Schatten (breit, weich) werden nicht verfolgt; Höchstlänge begrenzt
  4. Drähte nahe der Spitze im Bild VOR dem Wurf messen und die Spitze dagegen prüfen
  5. Status: BESTÄTIGT, wenn die Spitze mindestens UNC mm von jeder Feldgrenze entfernt ist, sonst GESCHÄTZT
Scheibenkoordinaten in mm: Bull = Ursprung, x rechts, y oben, 20 oben.
"""
import argparse, csv, glob, json, math, os, sys
import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import calibrate_reference as cal

# --- Parameter (vorläufig, an Sitzung 20261214-140322 eingestellt) ---
DIFF_THRESHOLD = 25        # Graustufen, Erkennung des Dartkörpers
MIN_AREA = 400             # px, kleinste Teilfläche
AXIS_CORRIDOR = 60         # px, Breite des Korridors um die Achse
OLD_DART_MARGIN = 6        # px: Sicherheitsrand um alte Darts
LOCAL_AXIS_LEN = 120       # px: Länge des Endstücks, aus dem die Dartrichtung bestimmt wird
MAX_AXIS_DEVIATION = 35.0  # Grad: größte erlaubte Abweichung von der senkrechten Richtung
MAX_TIP_MM = 40.0          # mm, Höchstlänge der Spitze (senkrecht zur Scheibe), in Pixel über die Kameralage
POINT_LENGTH_MM = float(os.environ.get('POINT_LENGTH_MM', '25'))  # sichtbare Spitzenlänge (Dart-Profil), senkrecht zur Scheibe gerechnet
EXTRAPOLATE = os.environ.get('EXTRAPOLATE', '0') == '1'
BARREL_MIN_WIDTH_PX = 12   # px: Ende des Bereichs mindestens so breit -> Barrel-Ende
TRACK_MIN_FRAC = 0.6       # Verfolgung kürzer als dieser Anteil der Profillänge -> Spitze über das Profil ergänzen
UNC_EXTRAPOLATED = 3.0     # mm, Unsicherheit einer über das Profil ergänzten Spitze
MIN_TIP_PX = 4             # px: kürzer gefundene Spitze gilt als nicht sichtbar …
TIP_RIDGE_END = 8.0        # … außer das Ende des Bereichs ist selbst schon eine schmale Linie (Spitze im Bereich)
RIDGE_MIN = 4.0            # Mindeststärke der Linie im Differenzbild
RIDGE_REL = 0.2            # relativ zur Stärke am Barrel-Ende
RIDGE_GAP = 6              # px, erlaubte Lücke (z. B. beim Kreuzen eines Drahts)
WIRE_CONTRAST = 15         # Graustufen, Draht hebt sich von beiden Seiten ab
UNC_MEASURED = 0.7         # mm, Unsicherheit wenn Draht im Bild gemessen
UNC_CALIB = 2.0            # mm, Unsicherheit wenn Draht nur aus der Kalibrierung
SHAFT_FIT = os.environ.get('SHAFT_FIT', '1') == '1'   # Korridor schrittweise am Schaft ausrichten (16.12.)
SHAFT_FIT_ITER = 4
GAP_TRIM_PX = float(os.environ.get('GAP_TRIM_PX', '20'))   # px Lücke entlang der Achse …
GAP_TRIM_MIN_PX = 300      # … vor einer kleinen Gruppe (bis so viele Pixel …
GAP_TRIM_FRAC = 0.02       # … bzw. dieser Anteil des Bereichs) am vorderen Ende: Gruppe verwerfen


class Board:
    """Kalibrierung + Kamerapose + Scheibenprofil."""

    def __init__(self, calib_result, width, height, focal35):
        self.G = np.array(calib_result['boardFromImage']).reshape(3, 3)
        self.H = np.linalg.inv(self.G)
        p = calib_result['profile']
        tw, dw = p['triple_width'], p['double_width']
        self.rings = dict(db=cal.DOUBLE_BULL, ob=cal.OUTER_BULL,
                          ti=p['triple_center'] - tw / 2, to=p['triple_center'] + tw / 2,
                          di=p['double_center'] - dw / 2, do=p['double_center'] + dw / 2)
        f = focal35 * math.hypot(width, height) / 43.27
        K = np.array([[f, 0, width / 2], [0, f, height / 2], [0, 0, 1.0]])
        M = np.linalg.inv(K) @ (self.H / self.H[2, 2])
        lam = 1 / np.linalg.norm(M[:, 0])
        r1, r2, t = M[:, 0] * lam, M[:, 1] * lam, M[:, 2] * lam
        if t[2] < 0:
            r1, r2, t = -r1, -r2, -t
        self.R = np.c_[r1, r2, np.cross(r1, r2)]
        self.t, self.K = t, K
        self.camera = -self.R.T @ t
        self.up_sign = np.sign(self.camera[2])

    def to_board(self, p):
        return cal.h_apply(self.G, [p])[0]

    def to_image(self, b):
        return cal.h_apply(self.H, [b])[0]

    def project(self, P):
        x = self.K @ (self.R @ P + self.t)
        return x[:2] / x[2]

    def dart_direction(self, img_pt):
        """Bildrichtung, in die ein senkrecht steckender Dart von der Scheibe absteht."""
        b = self.to_board(img_pt)
        p0 = self.project(np.array([b[0], b[1], 0.0]))
        p1 = self.project(np.array([b[0], b[1], self.up_sign * 60.0]))
        v = p1 - p0
        return v / np.linalg.norm(v)

    def field(self, b):
        r = math.hypot(*b)
        a = math.atan2(b[1], b[0])
        n = cal.SECTORS[int(((math.pi / 2 + cal.SECTOR / 2 - a) % (2 * math.pi)) // cal.SECTOR)]
        g = self.rings
        if r < g['db']: return 'DB'
        if r < g['ob']: return 'SB'
        if g['ti'] <= r <= g['to']: return f'T{n}'
        if g['di'] <= r <= g['do']: return f'D{n}'
        if r > g['do']: return 'Miss'
        return f'S{n}'

    def board_mask(self, width, height):
        ys, xs = np.mgrid[0:height:4, 0:width:4]
        q = cal.h_apply(self.G, np.c_[xs.ravel(), ys.ravel()])
        m = (np.hypot(q[:, 0], q[:, 1]) < self.rings['do'] + 30).reshape(xs.shape).astype(np.uint8)
        return cv2.resize(m, (width, height), interpolation=cv2.INTER_NEAREST)

    def nearby_boundaries(self, b, maxd=3.0):
        r = math.hypot(*b)
        a = math.atan2(b[1], b[0])
        out = []
        for R in self.rings.values():
            if abs(r - R) < maxd:
                out.append(('ring', R, r - R))
        if r > self.rings['ob']:
            for i in range(20):
                wa = cal.wire_angle(i)
                if math.cos(a - wa) > 0:
                    d = r * math.sin(a - wa)
                    if abs(d) < maxd:
                        out.append(('radial', wa, d))
        return out


def load(path):
    return cv2.imread(path, cv2.IMREAD_IGNORE_ORIENTATION | cv2.IMREAD_COLOR)


def detect_dart(board, before, after, mask, empty=None):
    """Neuer Dart zwischen zwei Bildern. Rückgabe dict oder None.

    [empty]: Leerbild der Runde (optional). Damit werden alte Darts ausgeblendet: alles, was schon im Bild
    vorher gegenüber dem Leerbild anders war, gehört zu bereits steckenden Darts – auch wenn der neue Dart
    sie angestoßen hat."""
    bb_, ba_ = cv2.GaussianBlur(before, (5, 5), 0), cv2.GaussianBlur(after, (5, 5), 0)
    d = cv2.absdiff(bb_, ba_).max(axis=2)
    m = ((d > DIFF_THRESHOLD) & (mask > 0)).astype(np.uint8)
    if empty is not None:
        be_ = cv2.GaussianBlur(empty, (5, 5), 0)
        old = (cv2.absdiff(bb_, be_).max(axis=2) > DIFF_THRESHOLD).astype(np.uint8)
        old = cv2.dilate(old, np.ones((OLD_DART_MARGIN * 2 + 1, OLD_DART_MARGIN * 2 + 1), np.uint8))
        new = (cv2.absdiff(ba_, be_).max(axis=2) > DIFF_THRESHOLD) & (old == 0)
        m = (m & new).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, lab, st, cen = cv2.connectedComponentsWithStats(m)
    keep = [i for i in range(1, n) if st[i, 4] > MIN_AREA]
    if not keep:
        return None
    big = max(keep, key=lambda i: st[i, 4])
    anchor = cen[big]
    u = board.dart_direction(anchor)
    yy, xx = np.nonzero(np.isin(lab, keep))
    P = np.c_[xx, yy].astype(float)
    if SHAFT_FIT:
        # Korridor am Schaft ausrichten: der Anker (Schwerpunkt) liegt oft im großen Flight, ein schräger Schaft läuft dann
        # mit der Spitze aus dem Korridor um die Richtung aus der Kameralage. Schrittweise Gerade durch die Hälfte der
        # Punkte zur Spitze hin legen (Richtung höchstens MAX_AXIS_DEVIATION von der Kameralage entfernt).
        u0 = u
        for _ in range(SHAFT_FIT_ITER):
            pp = np.array([-u[1], u[0]])
            sel = P[np.abs((P - anchor) @ pp) < AXIS_CORRIDOR]
            if len(sel) < 200:
                break
            t_ = (sel - anchor) @ u
            half = sel[t_ < np.median(t_)]
            if len(half) < 100:
                break
            c_ = half.mean(0)
            _, sv_, vt_ = np.linalg.svd(half - c_, full_matrices=False)
            d_ = vt_[0] if vt_[0] @ u0 > 0 else -vt_[0]
            if sv_[0] < 2.0 * sv_[1] or math.degrees(math.acos(min(1.0, float(d_ @ u0)))) > MAX_AXIS_DEVIATION:
                break
            anchor, u = c_, d_
    perp = np.array([-u[1], u[0]])
    P = P[np.abs((P - anchor) @ perp) < AXIS_CORRIDOR]
    tt = (P - anchor) @ u
    if GAP_TRIM_PX:
        # Kleine, abgetrennte Flecken vor dem Dart (Schatten, Spiegelung) nicht als Dart-Ende werten: vom vorderen Ende
        # her kleine Gruppen entfernen, die durch eine Lücke entlang der Achse vom Rest getrennt sind
        for _ in range(3):
            ts = np.sort(tt)
            small = max(GAP_TRIM_MIN_PX, int(GAP_TRIM_FRAC * len(ts)))
            gaps = np.nonzero(np.diff(ts[:small + 1]) > GAP_TRIM_PX)[0]
            if len(gaps) == 0:
                break
            cut = ts[gaps[-1] + 1]
            P, tt = P[tt >= cut], tt[tt >= cut]
    lo = np.percentile(tt, 0.3)
    # Tatsächliche Dartrichtung aus dem schlanken Ende des Bereichs (Darts stecken schräg); die Kameralage
    # bestimmt nur, welches Ende die Spitze ist
    near = P[tt < lo + LOCAL_AXIS_LEN]
    if len(near) > 50:
        mu = near.mean(0)
        _, sv, vt = np.linalg.svd(near - mu, full_matrices=False)
        d_loc = vt[0] if vt[0] @ u > 0 else -vt[0]
        if sv[0] > 2.5 * sv[1] and math.degrees(math.acos(min(1.0, float(d_loc @ u)))) < MAX_AXIS_DEVIATION:
            u = d_loc
            perp = np.array([-u[1], u[0]])
            tt = (P - anchor) @ u
            lo = np.percentile(tt, 0.3)
    low = P[tt < lo + 60]
    barrel = anchor + u * lo + perp * np.median((low - anchor) @ perp)
    # Breite am Ende des Bereichs: breit = Barrel (Spitze fehlt im Bereich), schmal = Spitze schon enthalten
    end_pts = P[(tt >= lo) & (tt < lo + 8)]
    end_width = float(np.ptp((end_pts - anchor) @ perp)) if len(end_pts) > 3 else 0.0

    dg = d.astype(np.float32)
    h, w = dg.shape

    def at(p, k):
        x, y = int(round(p[0] + perp[0] * k)), int(round(p[1] + perp[1] * k))
        return dg[min(max(y, 0), h - 1), min(max(x, 0), w - 1)]

    def ridge_at(p, k0):
        cen_ = np.mean([at(p, k) for k in (k0 - 1, k0, k0 + 1)])
        l_ = np.mean([at(p, k) for k in (k0 - 5, k0 - 4)])
        r_ = np.mean([at(p, k) for k in (k0 + 4, k0 + 5)])
        return min(abs(cen_ - l_), abs(cen_ - r_)) if (cen_ - l_) * (cen_ - r_) > 0 else 0.0

    def ridge(p, k_prev):
        best = (0.0, k_prev)
        for k in range(k_prev - 1, k_prev + 2):
            v = ridge_at(p, k)
            if v > best[0]:
                best = (v, k)
        return best

    ref = np.median([ridge(barrel + u * k, 0)[0] for k in range(2, 12)])
    # Höchstlänge: Bildlänge einer MAX_TIP_MM langen, senkrecht stehenden Spitze an dieser Stelle
    bb = board.to_board(barrel)
    max_ext = int(np.ceil(np.linalg.norm(board.project(np.array([bb[0], bb[1], 0.0]))
                                         - board.project(np.array([bb[0], bb[1], board.up_sign * MAX_TIP_MM])))))
    # Spur Schritt für Schritt nachführen (seitliche Lage folgt der Spitze)
    center = barrel.copy()
    last_pt = barrel.copy()
    last, miss = 0, 0
    for s in range(1, max_ext + 1):
        p = center - u
        vals = [at(p, k) for k in range(-4, 5)]
        ring = [at(p, k) for k in (-12, -10, 10, 12)]
        changed = max(vals) > 10 and max(vals) > 2.0 * max(np.median(ring), 3)
        rv, k_new = ridge(p, 0)
        if changed and rv > max(RIDGE_MIN, RIDGE_REL * ref):
            center = p + perp * k_new
            last, last_pt, miss = s, center.copy(), 0
        else:
            center = p
            miss += 1
            if miss > RIDGE_GAP:
                break
    tip = last_pt
    # Dart-Profil: bricht die Verfolgung deutlich vor der bekannten Spitzenlänge ab, Spitze ab Barrel-Ende ergänzen
    px_per_mm = max_ext / MAX_TIP_MM
    expected = POINT_LENGTH_MM * px_per_mm
    # Versuchsweise (Ergebnis 15.12.: verschlechtert, daher standardmäßig aus): Ergänzung über das Dart-Profil
    extrapolated = EXTRAPOLATE and last < TRACK_MIN_FRAC * expected and end_width >= BARREL_MIN_WIDTH_PX
    if extrapolated:
        tip = barrel - u * expected
    return dict(barrel=barrel, tip=tip, axis=u, extension=last, max_extension=max_ext, end_ridge=float(ref),
                extrapolated=bool(extrapolated), expected_px=float(expected), end_width=end_width, mask=m)


def wire_offset(board, gray_before, kind, val, tip_b, half_len=8.0, half_w=2.5, step=0.05):
    """Versatz (mm) des im Bild vor dem Wurf gemessenen Drahts gegenüber der Kalibrierung, oder None."""
    ws = np.arange(-half_w, half_w + 1e-9, step)
    k = int(round(0.8 / step))

    def sample(pts_mm):
        p = cal.h_apply(board.H, pts_mm).astype(np.float32)
        return cv2.remap(gray_before, p[:, 0].reshape(-1, 1), p[:, 1].reshape(-1, 1), cv2.INTER_LINEAR).ravel()

    def peak(v):
        v = cv2.GaussianBlur(v.reshape(1, -1), (1, 5), 0).ravel()
        hh = np.full_like(v, -1e9)
        for i in range(k, len(v) - k):
            if abs(ws[i]) <= 1.5:
                hh[i] = v[i] - max(v[i - k], v[i + k])
        i = int(np.argmax(hh))
        if hh[i] < WIRE_CONTRAST or hh[i - 1] < -1e8 or hh[i + 1] < -1e8:
            return None
        den = hh[i - 1] - 2 * hh[i] + hh[i + 1]
        return ws[i] + (0.5 * (hh[i - 1] - hh[i + 1]) / den if den != 0 else 0) * step

    offs = []
    if kind == 'radial':
        d = np.array([math.cos(val), math.sin(val)])
        n = np.array([-d[1], d[0]])
        r0 = float(tip_b @ d)
        for t in np.arange(r0 - half_len, r0 + half_len, 1.0):
            if t >= 17:
                offs.append(peak(sample(d * t + np.outer(ws, n))))
    else:
        a0 = math.atan2(tip_b[1], tip_b[0])
        for t in np.arange(-half_len, half_len, 1.0):
            a = a0 + t / val
            offs.append(peak(sample(np.outer(val + ws, [math.cos(a), math.sin(a)]))))
    offs = [o for o in offs if o is not None]
    return (float(np.median(offs)), len(offs)) if len(offs) >= 4 else (None, len(offs))


def classify(board, tip, axis, gray_before, extension=None, max_extension=None, end_ridge=None, extrapolated=False):
    """Feld, Abstand zur nächsten (gemessenen) Grenze, Status, Auswahl und Notizen."""
    b = board.to_board(tip)
    corrected = b.copy()
    min_d = 99.0
    notes = []
    spread = UNC_MEASURED
    for kind, val, dist in board.nearby_boundaries(b):
        off, n = wire_offset(board, gray_before, kind, val, b)
        if off is None:
            notes.append(f'{kind} nicht messbar')
            spread = UNC_CALIB
            min_d = min(min_d, abs(dist) * UNC_MEASURED / UNC_CALIB)
            continue
        nrm = np.array([-math.sin(val), math.cos(val)]) if kind == 'radial' else b / np.linalg.norm(b)
        corrected = corrected - nrm * off
        min_d = min(min_d, abs(dist - off))
        notes.append(f'{kind} {off:+.2f} mm -> {dist - off:+.2f} mm')
    field = board.field(corrected)
    status = 'BESTÄTIGT' if min_d >= UNC_MEASURED else 'GESCHÄTZT'
    if extrapolated:
        # Spitze über das Dart-Profil ergänzt: größere Unsicherheit; bestätigt nur mit genug Abstand zur Grenze
        raw_d = min([abs(dd) for _, _, dd in board.nearby_boundaries(b, maxd=UNC_EXTRAPOLATED + 1)] + [99.0])
        notes.append('Spitze über Profil ergänzt')
        spread = max(spread, UNC_EXTRAPOLATED)
        if raw_d < UNC_EXTRAPOLATED:
            status = 'GESCHÄTZT'
    # Ohne sichtbare Stahlspitze (verdeckt, Gruppe, Flight davor) ist der Eintrittspunkt nicht gesichert
    if not extrapolated and extension is not None and extension < MIN_TIP_PX and (end_ridge is None or end_ridge < TIP_RIDGE_END):
        status = 'GESCHÄTZT'; notes.append('Spitze nicht sichtbar'); spread = max(spread, UNC_CALIB)
    if extension is not None and max_extension is not None and extension >= max_extension:
        status = 'GESCHÄTZT'; notes.append('Spitze an Höchstlänge'); spread = max(spread, UNC_CALIB)
    choices = sorted({board.field(corrected + np.array([dx, dy]))
                      for dx in (-spread, 0, spread) for dy in (-spread, 0, spread)})
    return dict(field=field, board_mm=[float(x) for x in corrected], boundary_mm=float(min_d),
                status=status, choices=choices if status == 'GESCHÄTZT' else [field], notes=notes)


AGREE_PX = 15              # px: beide Verfahren gelten als einig, wenn die Spitzen so nah beieinander liegen
PREFER_FEWER_PROBLEMS = True  # uneinig: Ergebnis mit weniger Modell-Widersprüchen statt immer "nur Neues" (21.12.2026)


PER_IMAGE_CALIB = None     # gesetzt in main(), wenn eine Sitzung mehrere Kalibrierfotos hat

# --- Spitzen-Modell (optional, ONNX) ---
TIP_MODEL = None           # onnxruntime-Sitzung, gesetzt über --model
CROP_W, CROP_H, CROP_AX, CROP_AY = 96, 192, 48, 48   # wie tools/ml/train_tip.py
MODEL_CONF_MIN = 0.12      # darunter ist die Wärmekarte des Modells nicht eindeutig genug
MODEL_MAX_LATERAL_PX = 12  # Modell-Spitze höchstens so weit seitlich der Dartachse
MODEL_MAX_ALONG_MM = 45.0  # … und höchstens so weit (Spitzenlänge, senkrecht gerechnet) vor dem Barrel-Ende


def model_tip(after, anchor, up):
    """Spitze per Modell: Ausschnitt so gedreht, dass der Dart nach oben zeigt, Anker (Barrel-Ende) bei (48, 48)."""
    rot = math.degrees(math.atan2(up[1], up[0])) + 90.0
    M = cv2.getRotationMatrix2D((float(anchor[0]), float(anchor[1])), rot, 1.0)
    M[0, 2] += CROP_AX - anchor[0]
    M[1, 2] += CROP_AY - anchor[1]
    crop = cv2.warpAffine(after, M, (CROP_W, CROP_H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)
    x = cv2.cvtColor(crop, cv2.COLOR_BGR2RGB).astype(np.float32).transpose(2, 0, 1)[None] / 255.0
    xy, conf = TIP_MODEL.run(None, {'crop': x})
    Minv = cv2.invertAffineTransform(M)
    tip = Minv @ np.array([xy[0][0], xy[0][1], 1.0])
    return tip, float(conf[0])


def apply_model(det, after):
    if TIP_MODEL is None or det is None:
        return det
    tip, conf = model_tip(after, det['barrel'], det['axis'])
    # Gegenprüfung mit der klassischen Geometrie: Spitze muss auf der Achse und vor dem Barrel-Ende liegen
    u = det['axis']
    perp = np.array([-u[1], u[0]])
    v = tip - det['barrel']
    along = float(v @ (-u))
    lateral = float(abs(v @ perp))
    px_per_mm = det['max_extension'] / MAX_TIP_MM if det.get('max_extension') else 2.6
    problems = []
    if conf < MODEL_CONF_MIN:
        problems.append(f'Modell unsicher ({conf:.2f})')
    if lateral > MODEL_MAX_LATERAL_PX:
        problems.append(f'Modell-Spitze {lateral:.0f} px neben der Achse')
    if along < -10 or along > MODEL_MAX_ALONG_MM * px_per_mm:
        problems.append(f'Modell-Spitze {along:.0f} px entlang der Achse')
    det = dict(det)
    det['classic_dist_px'] = float(np.linalg.norm(tip - det['tip']))
    det['along_mm'] = along / px_per_mm
    det['lateral_px'] = lateral
    det['classic_ext'] = det['extension']
    det['px_per_mm'] = px_per_mm
    det.update(classic_tip=det['tip'], tip=tip, model_conf=conf, model_problems=problems, extension=None,
               max_extension=None, end_ridge=None, extrapolated=False)
    return det


def detect_and_classify(board, before, after, mask, empty, gray_before):
    """Erkennt den neuen Dart mit zwei Verfahren (größte Veränderung / nur Neues gegenüber dem Leerbild) und
    bewertet. Sind sie sich nicht einig oder findet nur eines etwas, ist der Wurf nicht eindeutig (GESCHÄTZT,
    Auswahl aus beiden)."""
    plain = apply_model(detect_dart(board, before, after, mask), after)
    fresh = apply_model(detect_dart(board, before, after, mask, empty), after) if empty is not None else None
    def cls(det):
        c = classify(board, det['tip'], det['axis'], gray_before, det['extension'], det['max_extension'], det['end_ridge'], det['extrapolated'])
        if det.get('model_problems'):
            # Modell und klassische Geometrie passen nicht zusammen: nicht bestätigen, Auswahl großzügig
            c['status'] = 'GESCHÄTZT'
            c['notes'] += det['model_problems']
            b = np.array(c['board_mm'])
            c['choices'] = sorted({c['field']} | {board.field(b + np.array([dx, dy]))
                                                  for dx in (-UNC_CALIB, 0, UNC_CALIB) for dy in (-UNC_CALIB, 0, UNC_CALIB)})
        return c
    if empty is None:
        return (plain, cls(plain)) if plain is not None else (None, None)
    if plain is None and fresh is None:
        return None, None
    if plain is not None and fresh is not None and np.linalg.norm(plain['tip'] - fresh['tip']) <= AGREE_PX:
        return fresh, cls(fresh)
    # uneinig oder nur ein Verfahren: nicht bestätigen. Vorrang hat das Ergebnis mit weniger Widersprüchen zwischen
    # Modell und Geometrie, bei Gleichstand "nur Neues" (21.12.2026: 57 uneinige Würfe, richtig 32 -> 43)
    primary = fresh if fresh is not None else plain
    if (PREFER_FEWER_PROBLEMS and plain is not None and fresh is not None
            and len(plain.get('model_problems') or []) < len(fresh.get('model_problems') or [])):
        primary = plain
    c = cls(primary)
    choices = list(c['choices'])
    other = (plain if primary is fresh else fresh) if (plain is not None and fresh is not None) else None
    if other is not None:
        for f in cls(other)['choices']:
            if f not in choices:
                choices.append(f)
    c['status'] = 'GESCHÄTZT'
    c['choices'] = sorted(set(choices) | {c['field']})
    c['notes'].append('Verfahren uneinig (angestoßener oder verdeckter Dart?)' if other is not None else 'nur ein Verfahren findet den Dart')
    return primary, c


def read_ground_truth(path):
    rows = []
    with open(path, encoding='utf-8') as f:
        for r in csv.reader((l for l in f if l.strip() and not l.startswith('#')), delimiter=';'):
            row = dict(image=r[0], reference=r[1], dart=r[2], field=r[3], note=r[4] if len(r) > 4 else '')
            if len(r) >= 10 and r[5]:
                # Prüfdatei aus CVAT-Markierungen: Lage der Spitze (Rohbild-Pixel, Scheiben-mm) und Sichtbarkeit
                row.update(tip_px=(float(r[5]), float(r[6])), tip_mm=(float(r[7]), float(r[8])), visibility=r[9])
            rows.append(row)
    return rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('session')
    ap.add_argument('--gt', help='Ground-Truth-CSV (image;reference;dart;field;note)')
    ap.add_argument('--calib', help='Kalibrierbild (Standard: letztes calib_*.jpg der Sitzung)')
    ap.add_argument('--out', default='detect_out')
    ap.add_argument('--model', help='Spitzen-Modell (ONNX) statt klassischer Spitzenverfolgung')
    ap.add_argument('--first', help='erst ab diesem Bild auswerten (z. B. img_0010.jpg)')
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    if a.model:
        import onnxruntime as ort
        global TIP_MODEL
        TIP_MODEL = ort.InferenceSession(a.model, providers=['CPUExecutionProvider'])
        print(f'Spitzen-Modell: {a.model}')

    calib_path = os.path.join(a.session, a.calib) if a.calib else sorted(glob.glob(os.path.join(a.session, 'calib_*.jpg')))[-1]
    _, _, _, _, _, cres = cal.calibrate(calib_path)
    exif = Image.open(calib_path).getexif().get_ifd(0x8769)
    focal35 = float(exif.get(41989) or 23)
    # Digitaler Zoom (App ab 17.12. bis 1,5×): wirksame Brennweite = 23 mm · Zoom, falls EXIF ihn nicht enthält
    meta = calib_path[:-4] + '.json'
    if os.path.exists(meta):
        focal35 = max(focal35, 23.0 * float(json.load(open(meta, encoding='utf-8')).get('zoomRatio', 1.0)))
    before0 = load(calib_path)
    h, w = before0.shape[:2]
    board = Board(cres, w, h, focal35)
    mask = board.board_mask(w, h)
    # Mehrere Kalibrierfotos (Neukalibrierung, Zoom): je Wurf das letzte davor mit gleichem Zoom verwenden
    global PER_IMAGE_CALIB
    calibs = sorted(glob.glob(os.path.join(a.session, 'calib_*.jpg')))
    if not a.calib and len(calibs) > 1:
        def zoom_of(path):
            m = path[:-4] + '.json'
            return float(json.load(open(m, encoding='utf-8')).get('zoomRatio', 1.0)) if os.path.exists(m) else 1.0
        def idx_of(path):
            return int(os.path.basename(path).split('_')[1].split('.')[0])
        cache = {}
        def board_for(path_):
            if path_ not in cache:
                try:
                    _, _, _, _, _, cr = cal.calibrate(path_)
                    f35 = max(float(Image.open(path_).getexif().get_ifd(0x8769).get(41989) or 23), 23.0 * zoom_of(path_))
                    bd = Board(cr, w, h, f35)
                    cache[path_] = (bd, bd.board_mask(w, h))
                except Exception as e:
                    print(f'{os.path.basename(path_)}: Kalibrierung fehlgeschlagen ({e})')
                    cache[path_] = None
            return cache[path_]
        def per_image(img_name):
            ip = os.path.join(a.session, img_name)
            z, i = zoom_of(ip), idx_of(ip)
            for cp in reversed(calibs):
                if idx_of(cp) <= i and abs(zoom_of(cp) - z) < 0.02:
                    r_ = board_for(cp)
                    if r_ is not None:
                        return r_
            return board, mask
        PER_IMAGE_CALIB = per_image
        print(f'{len(calibs)} Kalibrierfotos: je Wurf das letzte davor mit gleichem Zoom')
    print(f'Kalibrierung {os.path.basename(calib_path)}: Ringe {cres["rings"]["rms"]:.2f} mm, Drähte {cres["wires"]["rms"]:.2f} mm, '
          f'Kamera {np.round(board.camera)} mm (Abstand {np.linalg.norm(board.camera):.0f} mm)')

    if a.gt:
        throws = [r for r in read_ground_truth(a.gt) if r['reference'] and (not a.first or r['image'] >= a.first)]
    else:
        imgs = sorted(glob.glob(os.path.join(a.session, 'img_*.jpg')))
        throws = [dict(image=os.path.basename(imgs[i]), reference=os.path.basename(imgs[i - 1]), dart='', field='', note='')
                  for i in range(1, len(imgs))]

    results = []
    stats = dict(total=0, correct=0, confirmed=0, confirmed_wrong=0, estimated=0, in_choices=0, skipped=0)
    all_rows = read_ground_truth(a.gt) if a.gt else []
    last_empty = {}
    cur = None
    for r in all_rows:
        if r['field'] == 'empty':
            cur = r['image']
        last_empty[r['image']] = cur
    for t in throws:
        if t['field'] in ('occluded', 'unknown'):
            stats['skipped'] += 1
            print(f"{t['image']}: übersprungen ({t['field']})")
            continue
        before = load(os.path.join(a.session, t['reference']))
        after = load(os.path.join(a.session, t['image']))
        empty_name = last_empty.get(t['image'])
        empty_img = load(os.path.join(a.session, empty_name)) if empty_name and empty_name != t['reference'] else None
        gray = cv2.cvtColor(before, cv2.COLOR_BGR2GRAY).astype(np.float32)
        if PER_IMAGE_CALIB is not None:
            board, mask = PER_IMAGE_CALIB(t['image'])
        det, c = detect_and_classify(board, before, after, mask, empty_img, gray)
        if det is None:
            res = dict(image=t['image'], detected=False, expected=t['field'])
            print(f"{t['image']}: kein Dart gefunden (soll {t['field']})")
            results.append(res)
            stats['total'] += 1
            continue
        res = dict(image=t['image'], detected=True, expected=t['field'], tip_px=[float(x) for x in det['tip']],
                   extension_px=det['extension'], max_extension_px=det['max_extension'], **c)
        results.append(res)
        if 'tip_mm' in t:
            # Fehler der erkannten Spitze gegenüber der Markierung (mm auf der Scheibe), zerlegt in radial/quer
            gt = np.array(t['tip_mm'])
            det_mm = np.array(board.to_board(det['tip']))
            err = det_mm - gt
            radial = gt / max(np.linalg.norm(gt), 1e-9)
            res.update(error_mm=float(np.linalg.norm(err)), error_px=float(np.linalg.norm(det['tip'] - np.array(t['tip_px']))),
                       error_radial_mm=float(err @ radial), visibility=t.get('visibility', ''), dart=t['dart'])
        verdict = ''
        if t['field']:
            stats['total'] += 1
            ok = c['field'] == t['field']
            stats['correct'] += ok
            if c['status'] == 'BESTÄTIGT':
                stats['confirmed'] += 1
                stats['confirmed_wrong'] += not ok
            else:
                stats['estimated'] += 1
                stats['in_choices'] += t['field'] in c['choices']
            verdict = f"soll {t['field']:4s} {'OK    ' if ok else 'FALSCH'}"
        err_txt = f" | Fehler {res['error_mm']:4.1f} mm ({res['error_px']:4.0f} px)" if 'error_mm' in res else ''
        if 'model_conf' in det:
            res['model_conf'] = det['model_conf']
            res.update(along_mm=det.get('along_mm'), lateral_px=det.get('lateral_px'), area=int(det['mask'].sum()) if 'mask' in det else None)
            res.update(classic_dist_px=det.get('classic_dist_px'), classic_ext=det.get('classic_ext'),
                       px_per_mm=det.get('px_per_mm'), status_model=c['status'])
            err_txt += f" | Modell {det['model_conf']:.2f}"
        ext_txt = '' if det['extension'] is None else f" | Spitze {det['extension']}/{det['max_extension']} px"
        print(f"{t['image']}: {c['field']:4s} {verdict}{err_txt} | {c['status']:9s} Grenze {c['boundary_mm']:5.2f} mm {ext_txt}"
              + (f" | Auswahl {'/'.join(c['choices'])}" if c['status'] == 'GESCHÄTZT' else '')
              + (f" | {'; '.join(c['notes'])}" if c['notes'] else ''))

        # Ausschnitt mit Barrel-Ende (magenta), Spitze (gelb) und Achse
        vis = after.copy()
        x, y = det['tip'].astype(int)
        cv2.circle(vis, (x, y), 4, (0, 255, 255), 2)
        bx, by = det['barrel'].astype(int)
        cv2.circle(vis, (bx, by), 4, (255, 0, 255), 2)
        cv2.line(vis, (x, y), tuple((det['tip'] + det['axis'] * 150).astype(int)), (255, 255, 0), 1)
        crop = vis[max(0, y - 150):y + 150, max(0, x - 150):x + 150]
        cv2.putText(crop, f"{t['image'][4:8]} {c['field']} {c['status'][:4]}", (5, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 255), 2)
        cv2.imwrite(os.path.join(a.out, t['image'].replace('.jpg', '_tip.jpg')), crop)

    if a.gt and stats['total']:
        print(f"\nRichtig {stats['correct']}/{stats['total']} | BESTÄTIGT {stats['confirmed']} (davon falsch {stats['confirmed_wrong']}) | "
              f"GESCHÄTZT {stats['estimated']} (richtiges Feld in Auswahl {stats['in_choices']}) | übersprungen {stats['skipped']}")
    errs = [r for r in results if r.get('detected') and 'error_mm' in r]
    if errs:
        e = np.array([r['error_mm'] for r in errs])
        print(f"Fehler der Spitze (n={len(e)}): Median {np.median(e):.1f} mm, 80 % unter {np.percentile(e, 80):.1f} mm, "
              f"Maximum {e.max():.1f} mm")
        for key in ('dart', 'visibility'):
            groups = {}
            for r in errs:
                groups.setdefault(r.get(key) or '-', []).append(r['error_mm'])
            print(f"  nach {key}: " + ', '.join(f"{k} {np.median(v):.1f} mm (n={len(v)})" for k, v in sorted(groups.items())))
        conf = [r['error_mm'] for r in errs if r.get('status') == 'BESTÄTIGT']
        if conf:
            print(f"  nur BESTÄTIGT: Median {np.median(conf):.1f} mm, Maximum {max(conf):.1f} mm (n={len(conf)})")
    json.dump(dict(stats=stats, results=results), open(os.path.join(a.out, 'detections.json'), 'w'), indent=2, ensure_ascii=False)


if __name__ == '__main__':
    main()
