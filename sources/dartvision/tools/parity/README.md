# Vergleich Kotlin ↔ Python

Prüft, dass `:vision` (ThrowEvaluator) dasselbe liefert wie `tools/detect_reference.py`.
Ausführung unter Linux/WSL mit kotlinc 2.2.21 (nicht Teil des Gradle-Builds):

```bash
python3 dump_calib.py ../../DartVision/<sitzung> ../../prev/parity/<sitzung>_calib.json
kotlinc $(find ../../geometry/src/main ../../vision/src/main -name '*.kt') ParityRunner.kt -d parity.jar
java -Xmx3g -cp parity.jar:<kotlinc>/lib/kotlin-stdlib.jar ParityRunnerKt ../../DartVision/<sitzung> \
  ../groundtruth/<sitzung>_tips.csv ../../prev/parity/<sitzung>_calib.json <modell.onnx|-> <erstes Bild|-> out.tsv python3 ort_bridge.py
python3 compare.py out.tsv ../../prev/eval/<modell>/<sitzung>/detections.json
```

Das Modell rechnet dabei ONNX Runtime in Python (`ort_bridge.py`), den Ausschnitt baut Kotlin (`TipCrop`).
