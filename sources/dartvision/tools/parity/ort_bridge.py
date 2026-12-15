"""
Führt das Spitzen-Modell für den Kotlin-Vergleich aus: liest Eingabetensoren (float32, 3×192×96) von stdin,
schreibt je Tensor "x y conf" als Zeile nach stdout. Aufruf: python ort_bridge.py <modell.onnx>
"""
import sys
import numpy as np
import onnxruntime as ort

sess = ort.InferenceSession(sys.argv[1], providers=['CPUExecutionProvider'])
n = 3 * 192 * 96 * 4
inp = sys.stdin.buffer
while True:
    data = inp.read(n)
    if len(data) < n:
        break
    x = np.frombuffer(data, dtype='<f4').reshape(1, 3, 192, 96)
    xy, conf = sess.run(None, {'crop': x})
    sys.stdout.write(f'{xy[0][0]:.6f} {xy[0][1]:.6f} {float(conf[0]):.6f}\n')
    sys.stdout.flush()
