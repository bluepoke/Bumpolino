# Netcode mit GhostObjects auf Unity 6000.7 LTS

Fahrzeuge sollen sofort auf Eingaben reagieren und sich trotzdem auf allen PCs übereinstimmend anrempeln. Dafür muss jeder PC die Physik vorausberechnen und nach der Entscheidung des Gastgebers korrigieren. Wir verwenden deshalb Unity Netcode (`com.unity.netcode`, ab 7.3) mit GhostObjects auf Unity 6000.7 LTS; ein Spieler ist Gastgeber, einen dedizierten Server gibt es nicht.

## Considered Options

- **Netcode for GameObjects**: einfacher, simuliert Physik aber nur auf dem Gastgeber und kennt kein Zurückrollen. Rempler wären bei Mitspielern verzögert.
- **Unity 6000.5 mit direkten ECS-Ghosts**: ohne Unity-Update möglich, erfordert aber ECS und Unity Physics statt normaler GameObjects.

## Consequences

- Die gesamte Standard-Physikszene wird beim Korrigieren mehrfach neu berechnet. Die Zahl loser Hindernisse muss begrenzt bleiben, und rein optische Physik gehört in eine eigene Physikszene.
- Verlässt der Gastgeber das Spiel, endet das Rennen.
- Ein früher Prototyp muss zeigen, dass sich Rempeln über das Netz gut anfühlt. Scheitert er, wird diese Entscheidung ersetzt.
