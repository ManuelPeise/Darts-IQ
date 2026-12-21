"""Spitzen-Modell: findet in einem Ausschnitt (Dart zeigt nach oben) das Ende der Stahlspitze.
Eingabe 96x192 RGB, Anker (vermutetes Barrel-/Spitzenende der klassischen Erkennung) bei (48,48).
Ausgabe: Wärmekarte -> Soft-Argmax -> Koordinate. Verlust: L1 in Pixeln."""
import argparse, os, sys, math, time, json, warnings
import numpy as np, torch, torch.nn as nn, torch.nn.functional as F, cv2
DEVICE = torch.device("cuda" if torch.cuda.is_available() else "cpu")
W, H, AX, AY = 96, 192, 48, 48
# Bereich der Größenänderung beim Training. 17.12. mit 0,6–1,6 getestet: kaum weniger GESCHÄTZT, aber größere
# Ausreißer bei BESTÄTIGT (bis 23 mm) -> zurück auf ±10 % (ohne Zoom nicht nötig)
SCALE_MIN, SCALE_MAX = 0.9, 1.1

def sample_crop(patch, rng, train=True, s=None, jx=0.0, rot=0.0):
    """Ausschnitt so, als hätte die Erkennung den Anker s px oberhalb der Spitze (entlang der Achse) gefunden."""
    if train:
        s = rng.uniform(-30, 130); jx = rng.uniform(-12, 12); rot = rng.uniform(-12, 12)
        # Größe: leicht veränderter Kameraabstand (gleich verteilt im Log)
        sc = math.exp(rng.uniform(math.log(SCALE_MIN), math.log(SCALE_MAX)))
    else:
        sc = 1.0
    c = 192.0
    anchor = np.array([c + jx, c - s])
    # Drehung um den Anker (Fehler der Achsrichtung), dann Ausschnitt mit Anker bei (AX, AY)
    M = cv2.getRotationMatrix2D((float(anchor[0]), float(anchor[1])), rot, sc)
    M[0, 2] += AX - anchor[0]; M[1, 2] += AY - anchor[1]
    img = cv2.warpAffine(patch, M, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)
    tip = M @ np.array([c, c, 1.0])
    if train:
        if rng.random() < 0.5:
            img = img[:, ::-1].copy(); tip = np.array([W - 1 - tip[0], tip[1]])
        img = img.astype(np.float32)
        img = img * rng.uniform(0.7, 1.3) + rng.uniform(-25, 25)        # Helligkeit/Kontrast
        img = img * rng.uniform(0.9, 1.1, size=3)                        # Farbstich
        img += rng.normal(0, 3, img.shape)
        img = np.clip(img, 0, 255)
    return img.astype(np.float32) / 255.0, tip.astype(np.float32)

class Net(nn.Module):
    def __init__(self):
        super().__init__()
        def blk(i, o, s=1): return nn.Sequential(nn.Conv2d(i, o, 3, s, 1), nn.BatchNorm2d(o), nn.ReLU(inplace=True),
                                                 nn.Conv2d(o, o, 3, 1, 1), nn.BatchNorm2d(o), nn.ReLU(inplace=True))
        self.e1 = blk(3, 16); self.e2 = blk(16, 32, 2); self.e3 = blk(32, 48, 2); self.e4 = blk(48, 64, 2)
        self.d3 = blk(64 + 48, 48); self.d2 = blk(48 + 32, 32); self.d1 = blk(32 + 16, 16)
        self.out = nn.Conv2d(16, 1, 1)
    def forward(self, x):
        e1 = self.e1(x); e2 = self.e2(e1); e3 = self.e3(e2); e4 = self.e4(e3)
        d3 = self.d3(torch.cat([F.interpolate(e4, size=e3.shape[2:]), e3], 1))
        d2 = self.d2(torch.cat([F.interpolate(d3, size=e2.shape[2:]), e2], 1))
        d1 = self.d1(torch.cat([F.interpolate(d2, size=e1.shape[2:]), e1], 1))
        hm = self.out(d1)[:, 0]                       # (B,H,W)
        p = F.softmax(hm.flatten(1), 1).view_as(hm)
        ys = torch.arange(H, dtype=torch.float32, device=x.device); xs = torch.arange(W, dtype=torch.float32, device=x.device)
        y = (p.sum(2) * ys).sum(1); x = (p.sum(1) * xs).sum(1)
        conf = p.flatten(1).max(1).values
        return torch.stack([x, y], 1), conf

def to_tensor(b): return torch.from_numpy(np.stack(b)).permute(0, 3, 1, 2).to(DEVICE)

def train(patches, steps, seed=0, log=True, batch=16):
    rng = np.random.default_rng(seed); torch.manual_seed(seed)
    net = Net().to(DEVICE); opt = torch.optim.AdamW(net.parameters(), 2e-3, weight_decay=1e-4)
    sched = torch.optim.lr_scheduler.OneCycleLR(opt, 2e-3, total_steps=steps)
    t0 = time.time()
    for it in range(steps):
        idx = rng.integers(0, len(patches), batch)
        xs, ys = zip(*[sample_crop(patches[i], rng) for i in idx])
        pred, _ = net(to_tensor(xs)); loss = F.smooth_l1_loss(pred, torch.from_numpy(np.stack(ys)).to(DEVICE), beta=2.0)
        opt.zero_grad(); loss.backward(); opt.step(); sched.step()
        if log and (it % 200 == 0 or it == steps - 1):
            print(f'  Schritt {it:5d} Verlust {loss.item():6.2f} px  ({time.time()-t0:.0f} s)', flush=True)
    return net.eval()

@torch.no_grad()
def evaluate(net, patches, s_values=(0, 20, 40, 60, 80, 100, 120)):
    errs = {s: [] for s in s_values}
    for s in s_values:
        xs, ys = zip(*[sample_crop(p, None, train=False, s=s) for p in patches])
        pred, _ = net(to_tensor([x for x in xs]))
        e = (pred.cpu().numpy() - np.stack(ys)); errs[s] = np.hypot(e[:, 0], e[:, 1])
    return errs

def export_onnx(net, path):
    """Export für die App (Eingabe 1x3x192x96, Werte 0..1, RGB; Ausgabe Koordinate (x, y) und Eindeutigkeit)."""
    net = net.cpu().eval()
    warnings.filterwarnings('ignore', message='.*dynamic_axes.*')
    torch.onnx.export(net, torch.zeros(1, 3, H, W), path, input_names=['crop'], output_names=['tip_xy', 'confidence'],
                      opset_version=18, dynamic_axes={'crop': {0: 'n'}, 'tip_xy': {0: 'n'}, 'confidence': {0: 'n'}})
    # Gewichte in dieselbe Datei schreiben (eine Datei für die App statt .onnx + .onnx.data)
    import onnx
    model = onnx.load(path)
    onnx.save_model(model, path, save_as_external_data=False)
    data = path + '.data'
    if os.path.exists(data):
        try:
            os.remove(data)
        except OSError:
            pass


def load(paths):
    parts = [np.load(p) for p in paths]
    d = {k: np.concatenate([x[k] for x in parts]) for k in ('patches', 'dart_set', 'visibility', 'session')}
    # Ganz verdeckte Spitzen sind nur geschätzt: weder zum Lernen noch zum Messen verwenden
    keep = d['visibility'] != 'verdeckt'
    return {k: v[keep] for k, v in d.items()}


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description='Spitzen-Modell trainieren und testen')
    ap.add_argument('--train', nargs='*', default=[], help='Datensätze (npz) zum Trainieren')
    ap.add_argument('--eval-model', help='nicht trainieren, sondern dieses Modell (.pt) auf --test auswerten (Vergleich alt/neu)')
    ap.add_argument('--test', nargs='*', default=[], help='Datensätze (npz) zum Testen (nicht im Training!)')
    ap.add_argument('--steps', type=int, default=3000)
    ap.add_argument('--batch', type=int, default=16)
    ap.add_argument('--out', default='tip_net.pt')
    ap.add_argument('--onnx', help='zusätzlich als ONNX exportieren')
    ap.add_argument('--px-per-mm', type=float, default=3.3, help='nur für die grobe mm-Angabe')
    ap.add_argument('--threads', type=int, default=0, help='CPU-Threads (0 = automatisch)')
    a = ap.parse_args()
    if a.threads:
        torch.set_num_threads(a.threads)
    if a.eval_model:
        if not a.test:
            ap.error('--eval-model braucht --test')
        net = Net().to(DEVICE)
        net.load_state_dict(torch.load(a.eval_model, map_location=DEVICE))
        net.eval()
        print(f'Gerät: {DEVICE} | Auswertung von {a.eval_model} (kein Training)')
    else:
        if not a.train:
            ap.error('--train fehlt')
        tr = load(a.train)
        print(f'Gerät: {DEVICE} | Training: {len(tr["patches"])} Spitzen aus {", ".join(sorted(set(tr["session"])))} | '
              f'Dart-Sätze: {dict(zip(*np.unique(tr["dart_set"], return_counts=True)))}')
        net = train(tr['patches'], a.steps, batch=a.batch)
        torch.save(net.state_dict(), a.out)
        print(f'Modell gespeichert: {a.out}')
        if a.onnx:
            export_onnx(net, a.onnx)
            print(f'ONNX gespeichert: {a.onnx}')
    if a.test:
        te = load(a.test)
        errs = evaluate(net.to(DEVICE), te['patches'])
        allerr = np.concatenate(list(errs.values())) / a.px_per_mm
        print(f'Test: {len(te["patches"])} Spitzen aus {", ".join(sorted(set(te["session"])))}')
        for s_, e in errs.items():
            e = e / a.px_per_mm
            print(f'  Start {s_:3d} px vor der Spitze: Median {np.median(e):.1f} mm, 90 % unter {np.percentile(e, 90):.1f} mm')
        print(f'Gesamt: Median {np.median(allerr):.1f} mm, 90 % unter {np.percentile(allerr, 90):.1f} mm (grob, {a.px_per_mm} px/mm)')
        for k in sorted(set(te['session'])):
            m = te['session'] == k
            e = np.concatenate([errs[s_][m] for s_ in errs]) / a.px_per_mm
            print(f'  {k}: Median {np.median(e):.1f} mm, 90 % unter {np.percentile(e, 90):.1f} mm (n={int(m.sum())})')
        for k in sorted(set(te['dart_set'])):
            m = te['dart_set'] == k
            e = np.concatenate([errs[s_][m] for s_ in errs]) / a.px_per_mm
            print(f'  {k}: Median {np.median(e):.1f} mm, 90 % unter {np.percentile(e, 90):.1f} mm (n={int(m.sum())})')
