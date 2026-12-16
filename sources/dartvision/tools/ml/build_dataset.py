"""
Baut den Datensatz für das Spitzen-Modell aus CVAT-Markierungen.

Je markierter Spitze ein Ausschnitt (PATCH x PATCH, RGB) aus dem Rohbild, gedreht so, dass der Dart nach oben zeigt
(Dartrichtung aus der markierten Achse, sonst aus der Kameralage), Spitze genau in der Mitte.
Ausgabe: npz mit patches (N,P,P,3 uint8), session, image, visibility, dart_set, rot_deg.

Aufruf: python build_dataset.py <export.zip> <sitzungsordner> [--calib calib_0006.jpg] [--first img_0001.jpg] [--last img_0095.jpg] --out <datei.npz>
"""
import argparse, glob, math, os, sys
import numpy as np, cv2
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import calibrate_reference as cal
import detect_reference as dr
import import_cvat as ic

PATCH = 384


def patch_at(img, tip, up):
    """Ausschnitt um [tip], gedreht so, dass [up] (Bildrichtung vom Tip zum Dart) nach oben zeigt."""
    ang = math.degrees(math.atan2(up[1], up[0]))   # Winkel der Dartrichtung im Bild
    rot = ang + 90.0                                 # Drehung, die up auf (0,-1) bringt
    M = cv2.getRotationMatrix2D((float(tip[0]), float(tip[1])), rot, 1.0)
    M[0, 2] += PATCH / 2 - tip[0]
    M[1, 2] += PATCH / 2 - tip[1]
    return cv2.warpAffine(img, M, (PATCH, PATCH), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101), rot


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('export'); ap.add_argument('session')
    ap.add_argument('--calib'); ap.add_argument('--out', required=True)
    ap.add_argument('--first', help='nur Bilder ab diesem Namen (einschließlich)')
    ap.add_argument('--last', help='nur Bilder bis zu diesem Namen (einschließlich)')
    a = ap.parse_args()
    calib_path = os.path.join(a.session, a.calib) if a.calib else sorted(glob.glob(os.path.join(a.session, 'calib_*.jpg')))[-1]
    _, _, _, _, _, cres = cal.calibrate(calib_path)
    w_raw, h_raw = Image.open(calib_path).size
    board = dr.Board(cres, w_raw, h_raw, 23.0)
    root = ic.read_xml(a.export)
    sess = os.path.basename(os.path.normpath(a.session))
    P, meta = [], []
    for im in root.iter('image'):
        name = os.path.basename(im.get('name'))
        if (a.first and name < a.first) or (a.last and name > a.last):
            continue
        w_xml, h_xml = int(float(im.get('width'))), int(float(im.get('height')))
        path = os.path.join(a.session, name)
        orient = Image.open(path).getexif().get(274, 1)
        tips, axes = [], []
        for pt in im.iter('points'):
            if pt.get('label') == 'tip':
                x, y = map(float, pt.get('points').split(';')[0].split(','))
                attrs = {at.get('name'): at.text for at in pt.iter('attribute')}
                tips.append((np.array(ic.to_raw(x, y, w_xml, h_xml, w_raw, h_raw, orient)), attrs))
        for pl in im.iter('polyline'):
            if pl.get('label') == 'axis':
                pts = [np.array(ic.to_raw(*map(float, p.split(',')), w_xml, h_xml, w_raw, h_raw, orient))
                       for p in pl.get('points').split(';')]
                axes.append(pts)
        if not tips:
            continue
        img = cv2.imread(path, cv2.IMREAD_IGNORE_ORIENTATION | cv2.IMREAD_COLOR)
        for tip, attrs in tips:
            up = board.dart_direction(tip)
            src = 'pose'
            for ax in axes:   # markierte Achse, deren eines Ende an dieser Spitze liegt
                d0, d1 = np.linalg.norm(ax[0] - tip), np.linalg.norm(ax[-1] - tip)
                if min(d0, d1) < 15:
                    far = ax[-1] if d0 < d1 else ax[0]
                    v = far - tip
                    if np.linalg.norm(v) > 50:
                        up, src = v / np.linalg.norm(v), 'axis'
                    break
            patch, rot = patch_at(img, tip, up)
            P.append(cv2.cvtColor(patch, cv2.COLOR_BGR2RGB))
            meta.append((sess, name, attrs.get('visibility', ''), attrs.get('dart_set', ''), rot, src))
        print(f'{name}: {len(tips)} Spitzen', flush=True)
    m = np.array(meta, dtype=object)
    np.savez_compressed(a.out, patches=np.stack(P), session=m[:, 0].astype(str), image=m[:, 1].astype(str),
                        visibility=m[:, 2].astype(str), dart_set=m[:, 3].astype(str), rot_deg=m[:, 4].astype(float),
                        axis_source=m[:, 5].astype(str))
    print(f'{len(P)} Ausschnitte -> {a.out} (Achse aus Markierung: {sum(1 for x in meta if x[5] == "axis")})')


if __name__ == '__main__':
    main()
