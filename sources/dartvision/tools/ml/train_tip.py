"""Spitzen-Modell: findet in einem Ausschnitt (Dart zeigt nach oben) das Ende der Stahlspitze.
Eingabe 96x192 RGB, Anker (vermutetes Barrel-/Spitzenende der klassischen Erkennung) bei (48,48).
Ausgabe: Wärmekarte -> Soft-Argmax -> Koordinate. Verlust: L1 in Pixeln."""
import sys, math, time, json
import numpy as np, torch, torch.nn as nn, torch.nn.functional as F, cv2
torch.set_num_threads(2)
W, H, AX, AY = 96, 192, 48, 48

def sample_crop(patch, rng, train=True, s=None, jx=0.0, rot=0.0):
    """Ausschnitt so, als hätte die Erkennung den Anker s px oberhalb der Spitze (entlang der Achse) gefunden."""
    if train:
        s = rng.uniform(-30, 130); jx = rng.uniform(-12, 12); rot = rng.uniform(-12, 12); sc = rng.uniform(0.9, 1.1)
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
        ys = torch.arange(H, dtype=torch.float32); xs = torch.arange(W, dtype=torch.float32)
        y = (p.sum(2) * ys).sum(1); x = (p.sum(1) * xs).sum(1)
        conf = p.flatten(1).max(1).values
        return torch.stack([x, y], 1), conf

def to_tensor(b): return torch.from_numpy(np.stack(b)).permute(0, 3, 1, 2)

def train(patches, steps, seed=0, log=True):
    rng = np.random.default_rng(seed); torch.manual_seed(seed)
    net = Net(); opt = torch.optim.AdamW(net.parameters(), 2e-3, weight_decay=1e-4)
    sched = torch.optim.lr_scheduler.OneCycleLR(opt, 2e-3, total_steps=steps)
    t0 = time.time()
    for it in range(steps):
        idx = rng.integers(0, len(patches), 16)
        xs, ys = zip(*[sample_crop(patches[i], rng) for i in idx])
        pred, _ = net(to_tensor(xs)); loss = F.smooth_l1_loss(pred, torch.from_numpy(np.stack(ys)), beta=2.0)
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
        e = (pred.numpy() - np.stack(ys)); errs[s] = np.hypot(e[:, 0], e[:, 1])
    return errs

if __name__ == '__main__':
    d1 = np.load('s172133.npz'); d2 = np.load('s140322.npz')
    steps = int(sys.argv[1]) if len(sys.argv) > 1 else 1500
    print('Training auf Sitzung 172133 (199 Spitzen), Test auf Sitzung 140322 (35 Spitzen, andere Runde/Darts)')
    net = train(d1['patches'], steps)
    torch.save(net.state_dict(), 'tip_net_172133.pt')
    errs = evaluate(net, d2['patches'])
    PXMM = 3.3
    allerr = np.concatenate(list(errs.values()))
    for s, e in errs.items():
        print(f'  Anker {s:3d} px vor der Spitze: Median {np.median(e):4.1f} px ({np.median(e)/PXMM:.1f} mm), 90 % {np.percentile(e,90):5.1f} px')
    print(f'Gesamt: Median {np.median(allerr):.1f} px (~{np.median(allerr)/PXMM:.1f} mm), 90 % {np.percentile(allerr,90):.1f} px (~{np.percentile(allerr,90)/PXMM:.1f} mm)')
    ds = d2['dart_set']
    for k in sorted(set(ds)):
        e = np.concatenate([errs[s][ds == k] for s in errs]); print(f'  {k}: Median {np.median(e)/PXMM:.1f} mm, 90 % {np.percentile(e,90)/PXMM:.1f} mm (n={int((ds==k).sum())})')
