# Vergleich der verfügbaren Spielversionen

Verglichen wurden die sieben Spielordner unter
`Versionen-Backups`. Steam-Versionen waren
nicht Teil des Vergleichs. Dateiinhalte wurden anhand von SHA-256-Hashes
verglichen; die Hashes in den Tabellen sind zur besseren Lesbarkeit auf die
ersten 12 Stellen gekürzt.

## Überblick

| Variante | Dateien | Größe | Einordnung |
|---|---:|---:|---|
| Patrizier II Gold – CBS, niedrige Auflösung | 416 | 605,7 MiB | Deutsche CBS-Ausgabe |
| Patrizier II Gold – CBS, ResChanger | 422 | 610,8 MiB | Gleiche CBS-Spielbasis, zusätzliche bzw. geänderte Dateien |
| Patrician 3 – GOG, Englisch, original | 323 | 606,5 MiB | Englische GOG-Referenz |
| Patrician 3 – GOG, Englisch, P3WideScreen | 316 | 611,0 MiB | Englische Ausgabe mit modifiziertem Hauptprogramm |
| Patrician 3 – GOG, Französisch | 479 | 726,9 MiB | Französische Ausgabe mit eigenen Sprachdaten und zusätzlichen Dateien |
| Patrician 3 – GOG, Deutsch (German Patch), niedrige Auflösung | 468 | 626,8 MiB | Englische GOG-Basis mit deutschem Patch |
| Patrician 3 – GOG, Deutsch (German Patch), ResChanger | 474 | 631,9 MiB | Gleiche gepatchte deutsche Spielbasis, zusätzliche bzw. geänderte Dateien |

Über alle Ordner hinweg wurden 2.898 Dateien erfasst. Von 518 verschiedenen
relativen Dateipfaden kommen 242 in allen sieben Varianten vor. 34 Pfade
existieren in mehreren Ordnern mit unterschiedlichem Dateiinhalt. Weitere
Unterschiede betreffen vor allem Spielstände, Routen, Backups und
versionsspezifische Dateien.

## Hauptprogramme

Die Spiel-EXE-Dateien haben keine auslesbaren eingebetteten Datei- oder
Produktversionsnummern. Größe und SHA-256 sind daher die zuverlässigeren
Merkmale:

| Variante / Datei | Größe | SHA-256 (Anfang) | Befund |
|---|---:|---|---|
| P3 Englisch, original: `Patrician3.exe` | 2.961.408 B | `FE436DC5F8AD` | Referenzprogramm |
| P3 Englisch, P3WideScreen: `Patrician3.exe` | 2.961.408 B | `E710F307C4F5` | Geändert; die danebenliegende `Patrician3.exe.bak` stimmt mit der englischen Original-EXE überein |
| P3 Französisch: `Patrician3.exe` | 2.961.408 B | `67148844399A` | Eigenständige EXE |
| P3 Deutsch: `Patrician3.exe` | 2.965.501 B | `ECAA8B823E7A` | Gepatchte EXE; in beiden deutschen Ordnern identisch |
| CBS: `Patrizier 2.exe` | 2.961.408 B | `75D220FA2825` | Eigenständige CBS-EXE; in beiden CBS-Ordnern identisch |
| CBS, ResChanger: `newPatrizier.exe` | 2.961.408 B | `95B52600AF31` | Abweichend von `Patrizier 2.exe` |

Gleiche Dateigröße bedeutet nicht gleiche Spielversion: Die englische,
französische und CBS-EXE sind gleich groß, haben aber unterschiedliche Hashes.
Die CBS-Ausgabe ist somit nicht bloß eine weitere Sprachvariante von
Patrician 3.

## Sprach- und Spieldaten

- Die englischen P3-Ordner verwenden `p2arch0_eng.cpr` und `p2arch1_eng.cpr`.
- Die französische P3-Ausgabe verwendet `p2arch0_fra.cpr` und
  `p2arch1_fra.cpr`; auch `Maps\Standard24.gmf` und die Intro-Videos weichen
  von der englischen Ausgabe ab.
- Beide deutschen P3-Ordner enthalten `p2arch0.cpr` (240.008.992 B) und
  dieselbe gepatchte `Patrician3.exe`.
- Die CBS-Ordner enthalten ebenfalls `p2arch0.cpr` derselben Größe, jedoch
  mit anderem Inhalt als in der deutschen P3-Ausgabe.

## Auflösung und Mods

Die als ResChanger bezeichneten Ordner enthalten gegenüber den jeweiligen
niedrigen Auflösungsvarianten zusätzliche oder geänderte Dateien. Beispiele
sind `ddraw_Dll.dll` und Dateien unter `scripts`. P3WideScreen enthält eine
veränderte `Patrician3.exe`; ihre Sicherungskopie entspricht der englischen
Original-EXE.

Die Ordnerbezeichnungen allein belegen jedoch nicht die tatsächlich aktive
Spielauflösung: In allen geprüften `P2.cfg`-Dateien steht
`AUFLOESUNG=2`. In den vorhandenen `scripts\screenGame.ini`-Dateien steht
außerdem `Size=800 600`. Daraus lässt sich ohne Laufzeittest nicht sicher
ableiten, welche Auflösung das Spiel mit den jeweiligen Modifikationen
tatsächlich verwendet.

## Bedeutung für P3Tool

Die sieben Ordner enthalten nur drei Programmstände, erkennbar am Zeitstempel im
Programmkopf. P3Tool wählt danach die Startadressen (Tabelle in `PROJECT_NOTES.md`,
Abschnitt 3.A); der Aufbau der Spieldaten ist in allen drei Ständen gleich:

| Programmstand | Ordner |
|---|---|
| Englisch `0x3F544D3C` | GOG englisch original, P3WideScreen (19 Bytes geändert), Steam (mit Kopierschutz verpackt) |
| Deutsch `0x3E1988D0` | GOG deutsch (German Patch), CBS, jeweils auch mit ResChanger |
| Französisch `0x3F41F560` | GOG französisch |

**Im laufenden Spiel geprüft (CBS mit ResChanger, 12.07.1306):** Erkennung, Städte, Händler, Schiffe, Kapitäne, Termine, Kredite, Landesfürst, Importe, Verlaufsstatistik, Seekarte und Warenbilder werden richtig gelesen. Das Kreditbüro-Fenster war dabei nicht geöffnet.

**Steam (englisch, 29.12.2026):** `Patrician3.exe` hat 3.313.664 Byte und den Hash `21ACA7AE64AB`. Der Kopierschutz fügt den Abschnitt `.bind` an; Zeitstempel, Basisadresse und die Lage der übrigen Abschnitte gleichen der GOG-Fassung. P3Tool erkennt sie im laufenden Spiel; Städte, Händler, Schiffe, Kapitäne, Termine, Verlauf und Karte werden richtig gelesen (Spielstand vom 27.12.1307: Stadtkasse Memel 181.263 und Einwohner Lübeck 8.558 wie in der GOG-Fassung). Der Kompatibilitätsmodus `WINXPSP2` startet das Spiel mit Administratorrechten; dann kann P3Tool es nicht lesen (`MemoryReader.IsAccessDenied` löst den Hinweis aus). Mit Windows-7-Kompatibilität läuft das Spiel laut Nutzer, und P3Tool erkennt es ohne Administratorrechte.

**Auflösung:** ResChanger und P3WideScreen ändern im Programm jeweils nur 19 Bytes; Größe, Zeitstempel und damit die Adressen bleiben gleich. P3Tool liest den Speicher und nicht den Bildschirm, die Auflösung spielt also keine Rolle.

Der German Patch setzt das Programm der CBS-Ausgabe ein (71 Bytes Unterschied).
Im laufenden Spiel geprüft sind Englisch (Original), Französisch und Deutsch (German Patch mit
ResChanger), die übrigen Ausgaben nur anhand der Programmdateien.
## Einschränkungen des Vergleichs

Die erfassten Ordner sind keine sauberen Installationsabbilder. Sie enthalten
unterschiedliche Spielstände und persönliche Zusatzdateien; der französische
Ordner enthält zum Beispiel zusätzlich ein verschachteltes Cloud-Sync-Backup
von Spielständen. Dateizahlen und Ordnergrößen spiegeln daher nicht nur
Unterschiede der Installationsversionen wider. Ein Laufzeittest der
Auflösungsmods und ein Test der Speicherlayouts im Spiel waren nicht Teil
dieses Dateivergleichs.
