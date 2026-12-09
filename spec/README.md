# Spezifikation

Fachliche Regeln von Darts-IQ. Was hier steht, ist verbindlich; der Code folgt der Spezifikation, nicht umgekehrt.

| Datei | Inhalt |
| --- | --- |
| [x01.md](x01.md) | X01: Wurfkodierung, In/Out, Bust, Legs und Sätze, Anwurf, Undo, Ereignisse |
| [checkout.md](checkout.md) | Checkout-Wege und ihre Rangfolge |
| [cases/](cases/) | Testfälle als JSON, die die Backend-Tests direkt einlesen |
| [tools/](tools/) | Referenz-Implementierung in Python (nur Standardbibliothek), die die Testfälle erzeugt |

Testfälle neu erzeugen bzw. prüfen, ob sie aktuell sind:

```
python3 spec/tools/build_cases.py
python3 spec/tools/build_cases.py --check
```

Regeländerungen: Spezifikation anpassen, Regelversion erhöhen, Referenz-Implementierung anpassen, Testfälle neu erzeugen und den Diff der JSON-Dateien im PR prüfen.
