# Sicherheit

## Unterstützte Versionen

Sicherheitskorrekturen gibt es für das jeweils neueste Release und den aktuellen Stand des `main`-Branches. Ältere Versionen werden nicht gepflegt.

## Sicherheitslücke melden

Bitte melde Sicherheitslücken **nicht** über ein öffentliches Issue, sondern vertraulich über GitHub: Reiter **Security**, dann **Report a vulnerability**. Die Meldung sehen nur die Betreuer des Repositorys.

Hilfreich sind:
- die betroffene Version (steht im Hauptmenü des Spiels) oder der Commit,
- Schritte, mit denen sich das Problem nachvollziehen lässt,
- was ein Angreifer damit erreichen könnte, zum Beispiel einen Mitspieler im Online-Koop zum Absturz bringen oder fremde Befehle ausführen.

Wir melden uns, sobald wir die Meldung gesehen haben, und geben Bescheid, wenn eine Korrektur veröffentlicht ist.

## Zum Online-Koop

Im Mehrspieler-Modus ist der Host die maßgebliche Instanz: Er rechnet die Spielwelt, Mitspieler schicken nur Befehle. Verbindungen laufen über Unity Relay (Raum-Code) oder direkt im lokalen Netzwerk. Hinweise, wie sich das umgehen oder missbrauchen lässt, bitte ebenfalls auf dem vertraulichen Weg melden.
