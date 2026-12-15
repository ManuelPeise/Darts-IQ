"""
Übernimmt ein trainiertes Spitzen-Modell in die App: speichert es als EINE Datei (ohne .onnx.data) unter
app/src/main/assets/tip_net.onnx, trägt den Namen in tip_net.txt ein und prüft, dass beide gleich rechnen.

Aufruf: python export_app_model.py [modell.onnx]   (ohne Angabe: neuestes Modell in tools/ml/models)
"""
import glob, os, sys
import numpy as np
import onnx
import onnxruntime as ort

ml = os.path.dirname(os.path.abspath(__file__))
root = os.path.dirname(os.path.dirname(ml))
src = sys.argv[1] if len(sys.argv) > 1 else max(glob.glob(os.path.join(ml, 'models', '*.onnx')), key=os.path.getmtime)
assets = os.path.join(root, 'app', 'src', 'main', 'assets')
os.makedirs(assets, exist_ok=True)
dst = os.path.join(assets, 'tip_net.onnx')

onnx.save_model(onnx.load(src, load_external_data=True), dst, save_as_external_data=False)
x = np.random.default_rng(0).random((1, 3, 192, 96), dtype=np.float32)
a = ort.InferenceSession(src, providers=['CPUExecutionProvider']).run(None, {'crop': x})
b = ort.InferenceSession(dst, providers=['CPUExecutionProvider']).run(None, {'crop': x})
diff = max(float(np.abs(p - q).max()) for p, q in zip(a, b))
if diff > 1e-5:
    sys.exit(f'Abweichung {diff} zwischen {src} und {dst}')
name = os.path.splitext(os.path.basename(src))[0]
with open(os.path.join(assets, 'tip_net.txt'), 'w', encoding='utf-8', newline='') as f:
    f.write(name + '\r\n')
print(f'{name} -> {dst} ({os.path.getsize(dst) // 1024} KB). App neu bauen und installieren.')
