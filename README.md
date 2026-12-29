# P3Tool

**[⬇ P3Tool.exe herunterladen / Download / Télécharger](https://github.com/HanseFox/P3Tool/releases/latest/download/P3Tool.exe)** · Windows 10/11 (64 Bit)

## Deutsch

P3Tool läuft neben **Patrizier II Gold** oder **Patrician III** und zeigt die Werte deiner laufenden Partie: Konvoiplaner mit fertigen Autorouten, Kontorverwalter, Handlungsbedarf, Städte, Händler, Schiffe, Kneipen und Verlauf. Es liest das Spiel nur aus und verändert nichts.

1. `P3Tool.exe` über den Link oben herunterladen und in einen eigenen Ordner legen. Eine Installation ist nicht nötig.
2. Spiel starten und einen Spielstand laden.
3. `P3Tool.exe` doppelklicken und „Jetzt aktualisieren“ wählen.

- **Windows warnt beim ersten Start?** Die Datei ist nicht signiert. Mit „Weitere Informationen“ und „Trotzdem ausführen“ startet sie. Die Prüfsumme (SHA-256) steht bei jeder Version unter [Releases](https://github.com/HanseFox/P3Tool/releases).
- **Spiel wird nicht erkannt?** Starte es nicht als Administrator und nicht mit Windows-XP-Kompatibilität, sondern mit Windows-7-Kompatibilität.
- **Quellcode:** oben auf „Code“ und „Download ZIP“ klicken.
- **Fehler oder bessere Übersetzung gefunden?** Schreib es unter [Issues](https://github.com/HanseFox/P3Tool/issues).

## English

P3Tool runs next to **Patrician III** or **Patrizier II Gold** and shows the figures of your current game: convoy planner with complete trade routes, administrators, to-do list, towns, merchants, ships, taverns and history. It only reads the game and changes nothing.

1. Download `P3Tool.exe` with the link above and put it in a folder of its own. No installation is needed.
2. Start the game and load a savegame.
3. Double-click `P3Tool.exe` and choose “Refresh now”.

- **Windows shows a warning on first start?** The file is not signed. “More info” and “Run anyway” will start it. The checksum (SHA-256) is listed with each version under [Releases](https://github.com/HanseFox/P3Tool/releases).
- **Game not detected?** Do not start it as administrator or with Windows XP compatibility. Use Windows 7 compatibility instead.
- **Source code:** click “Code” and “Download ZIP” above. Code comments and notes are in German.
- **Found a bug or a better translation?** Please post it under [Issues](https://github.com/HanseFox/P3Tool/issues).

## Français

P3Tool fonctionne à côté de **Patrician III** ou de **Patrizier II Gold** et affiche les valeurs de votre partie en cours : planificateur de convois avec routes commerciales complètes, administrateurs, points à traiter, villes, marchands, navires, tavernes et évolution. Il lit seulement le jeu et ne modifie rien.

1. Téléchargez `P3Tool.exe` avec le lien ci-dessus et placez-le dans son propre dossier. Aucune installation n'est nécessaire.
2. Lancez le jeu et chargez une partie.
3. Double-cliquez sur `P3Tool.exe` et choisissez « Actualiser ».

- **Windows affiche un avertissement au premier lancement ?** Le fichier n'est pas signé. « Informations complémentaires » puis « Exécuter quand même » permet de le lancer. La somme de contrôle (SHA-256) figure avec chaque version sous [Releases](https://github.com/HanseFox/P3Tool/releases).
- **Le jeu n'est pas détecté ?** Ne le lancez ni en tant qu'administrateur ni avec la compatibilité Windows XP, mais avec la compatibilité Windows 7.
- **Code source :** cliquez en haut sur « Code » puis « Download ZIP ». Les commentaires et les notes sont en allemand.
- **Une erreur ou une meilleure traduction ?** Signalez-la sous [Issues](https://github.com/HanseFox/P3Tool/issues).

## Lizenz / License / Licence

[CC BY-NC 4.0](LICENSE.md)

---

# Ausführliche Beschreibung (deutsch)

Windows-Desktop-Anwendung (.NET 8 / WPF) zur **rein lesenden** Echtzeit-Datenauslesung, Übersicht und Konvoiplanung für **Patrizier 2 Gold / Patrician 3** unter Windows 10/11.

> **Wichtig:** P3Tool verwendet ausschließlich lesenden Speicherzugriff (`ReadProcessMemory`, `PROCESS_VM_READ`) und **schreibt niemals** in den Spielprozess.

---

## Funktionen

- **Übersicht:** Welt- und Kartendaten (Datum, Jahreszeit, Gesamtbevölkerung, Stadtkassen gesamt, Städte, Schiffe, Händler, Kontore), Bevölkerungsverteilung der Hanse sowie Spielerdaten (Name, Geburtsdatum und Alter, Ehepartner, Hochzeitsdatum, Kinder, Kontostand, Heimatstadt, eigene Schiffe, Kontore, Betriebe). Dazu Eldermann, Wahltermine, Ämter, Rang und Ansehen, Firmenwert, Rathaus-Aushänge und Kontorverwalter.
- **Handlungsbedarf:** Alles, was gerade Aufmerksamkeit braucht (Mangel, Pest, Belagerung, unzufriedene Landesfürsten, fehlende Ausbauten, gesichtete Piraten, freie Kapitäne, volle Wohnhäuser, unterbesetzte Betriebe, knappe Rohstoffe, Importe, Pech, Stadtwache, Stadtkasse, unversorgte Städte, unklare Schiffe, Anklagen, Abschied von Kapitänen, vergebbare Kredite mit und ohne Ausfallrisiko, verkaufbare und rückkaufbare Anteile), dazu Termine mit Mauerbau-Tagen und Hanseaufträge. Nach Art filterbar, Schwellen einstellbar.
- **Warenbilanz:** Mangel und Überschuss jeder Ware in der ganzen Hanse und je Regionallager, mit Mauerbau und Winter. Reiter „Importe“: tägliche Importe je Stadt mit den Marktbeständen, ab denen sie nachlassen, dazu die vier möglichen Zielstädte der Gewürzlieferungen, jeweils mit Kaufempfehlung für den Kontorverwalter.
- **Kredite & Anteile:** laufende Kredite, aufnehmbare und vergebbare Kredite aller Städte mit Ausfallrisiko je Zinsstufe, möglicher Anteilshandel.
- **Konvoiplaner & Kontorverwalter:** Führt Schritt für Schritt vom Lager bis zur geladenen Route. Erkennt vorhandene Konvois und rechnet mit ihrem echten Laderaum; Reservetage und das Zurückholen von Resten sind einstellbar. Berechnung der benötigten Lademengen mit den Fahrzeiten des Spiels nach Schiffstyp und Auslastung sowie Bürger- und Spielerbetriebsverbrauch (ohne Waffen und ohne selbst-/unzugeordnete Städte). Zeigt den nötigen Laderaum je Stadt, die Rückfracht, Kauf- und Verkaufsanweisungen für die Kontorverwalter (Preis und Menge), die Vollversorgung je Region mit dem Beitrag jeder Stadt, neue Betriebe je Region für ein wählbares Ziel und eine wählbare Bauweise, die empfohlene Ausbaureihenfolge, den Ausgleich der Regionen und auf der Lieferkarte alle Lieferungen zwischen Städten und Lagern (nach Region, Ware und Stadt gefiltert) und exportiert für die angekreuzten Städte `.rou`-Dateien in den Ordner `Route\`.
- **Städte-Vergleich:** Vergleichsansichten über alle Städte für Warenbestand (Vorrat), Kauf- und Verkaufspreise, Stadtkassen, Produktion und Verbrauch je Woche (Stadt, eigene Betriebe, Gegner, Bürger getrennt und zusammen), Waffen beim Waffenschmied, Effizienz (`+` / `−`), Bevölkerung, Bürgerzufriedenheit, eigene und alle Betriebe, Belegung der Wohnhäuser, Mangel und Überschuss, Politik und Steuern, Ausbau und Werften.
- **Stadt-Übersicht:** Durchschaltbare Detailansicht je Stadt (Stadtkasse, Bevölkerung mit Zufriedenheit und am meisten fehlenden Waren, 20 Handelswaren inkl. Kauf-/Verkaufspreis/Effizienz/Produktion/Verbrauch/Schwund und Hinweisen auf Mangel, hohe Preise und Überschuss, Belegung der Wohnhäuser, eigene und alle Betriebe, Politik, Landesfürst mit Lieferverträgen, Festtag und Festwaren, Kirche und Armenspeisung, Wahlprognose, Ratsherren im Badhaus und ab wann ein neuer Besuch lohnt, Anträge im Stadtrat, Garnison, Waffenschmied, eigenes Kontor mit Wochenabrechnung und Verwalteranweisungen, Abrechnung der Stadtkasse, Ausbau, Werft mit Baupreisen, Kneipe) sowie Button **„Städte-Daten exportieren“**.
- **Heirat:** Eigener Ehepartner mit Porträt oder Stand der Vermittlung samt Empfehlung, dazu alle möglichen Ehepartner nach ihrem Ansehensbonus.
- **Verlauf:** Grafiken und Tabellen über Tage, Wochen, Monate und Jahre: Firmenwert, Einnahmen und Ausgaben, Schiffe, Betriebe und Ansehen aller Händler; Einwohner, Zufriedenheit, Schiffsankünfte, Bestand, Herstellung und Verbrauch aller Städte aus der Statistik des Spiels. Mehrere Waren zugleich und einzelne Werte wählbar. Preise, Stadtkasse, Bestand der eigenen Kontore, eigenes Ansehen (außer in der Heimatstadt), Stadtwache, Auslastung der Wohnhäuser und Wohlwollen der Landesfürsten zeichnet P3Tool selbst auf, solange es Daten liest.
- **Betriebe:** Eigene Produktionsbetriebe über alle Städte mit Filter nach Stadt und Betriebstyp, Beschäftigten und Arbeitsplätzen, Effizienz und Summen nach Betriebstyp.
- **Händler-Übersicht:** Validierte Spieler- und KI-Händler mit Kontostand, Heimatstadt, Geburtsdatum, Ehepartner, Kindern, Rang, Ansehen, Firmenwert, Kontor-Städten sowie aufklappbaren Listen für **Schiffe** und **Betriebe insgesamt** (Art, Anzahl, Stadt).
- **Schiffe:** Tabelle (Index, Name, Typ, Ausbaustufe, Händler, Konvoi-ID, Status als Text, Zustand, Kapitän mit Alter, Handel, Navigation und Kampf (abgerundet wie im Spiel, per Schalter mit Kommastelle), Matrosen, Wochenlohn, Bewaffnung, Entermesser, Position, Laderaum, Beladung, Warenwert (Einkaufswert der Ladung), Ladung, Zielhafen, voraussichtliche Ankunft, Letzter Hafen, Autoroute, Reparaturhafen) mit CSV-Export; ausgewählte Schiffe zeigt die Seekarte des Spiels mit dessen Schiffssymbolen, Fahrtrichtung und Wappen, auf Wunsch zusätzlich alle Piraten.
- **Routen & Konvois:** Autorouten mit allen Halten, Ladeanweisungen und Reparaturhäfen sowie alle Konvois mit Schiffen, Ziel, Ankunft und Beladung.
- **Kneipen-Suche:** Kapitäne, Piraten, Matrosen, Händler und Aufträge aller Kneipen, filterbar nach Text und Stadt. Häkchen bestimmen, welche Gastarten in der Liste stehen (ohne Häkchen alle); bei mehreren hat jede Art ihre eigene Farbe.
- **Über P3Tool:** Versionsnummer, Credits und Copyright.
- **Rechner:** Gesamtpreis für Handelsmengen, Kreditrisiko, Preis und Warenbedarf für Feste und Bestechungshöhe.
- **Datenbrowser:** Sämtliche Datensätze des Spiels (Städte, Gebäude, Kontore, Händler, Schiffe, Konvois, Personen, Routenhalte, Termine, Briefe, Landesfürsten, Belagerungen und mehr) mit jeder einzelnen Angabe, Suche und Hinweis, ob die Bedeutung geprüft, vermutet oder offen ist. Speicheradressen und Prozessdaten sind ausklappbar.
- **Sprachen:** Deutsch, Englisch und Französisch mit den Bezeichnungen des Spiels. „Automatisch“ richtet sich nach der laufenden Spielversion; in den Einstellungen ist eine feste Sprache wählbar.
- **Einstellungen:**
  - Optionale **Live-Aktualisierung** (Standard: manuell per **„Jetzt aktualisieren“**).
  - **Anzeige:** Schwelle für stark ausgelastete Wohnhäuser, Fähigkeiten mit Kommastelle.
  - **Erinnerung und Handlungsbedarf:** Mauerbau-Ton an/aus, Schwellen für Betriebe, Pech und Stadtwache.
  - **Gesamt-Tabellenexport (`.xlsx`)** für frei auswählbare Menüs (ein Tabellenblatt pro Menü, ohne externe Office-/NuGet-Abhängigkeiten).
  - **Verbindungsdiagnose & `GameWorld`-Fallback:** Zeitgestempeltes Erkennungs-Log, erneuter Verbindungsversuch und manuelle Eingabe der `GameWorld`-Adresse (hex) für unbekannte Spielversionen.
- **Spaltenauswahl:** Der Knopf „Spalten…“ über jeder Tabelle oder ein Rechtsklick auf einen Spaltenkopf blendet Spalten jeder Tabelle ein und aus.
- **Mauerbau-Erinnerung:** Läuft automatisch im Hintergrund und spielt einen Erinnerungston bei Tageswechsel auf den jeweiligen Erinnerungstag (abschaltbar).

---

## Export-Dateien & Pfade

Bei Namenskollisionen wird statt zu überschreiben automatisch das Suffix `0`, `1`, … angehängt.

| Export | Zielordner | Dateiname |
| :--- | :--- | :--- |
| **Städte-Daten (CSV)** | `Export\` | `[yy][MM][dd]-TownData.csv` *(mit `isHub` in Zeile 6 und Lager-Zuordnung in Zeilen 54–93)* |
| **Schiffsliste (CSV)** | `Export\` | `Schiffsliste-[yy][MM][dd].csv` *(sprachabhängig: `Ship list` / `Liste des navires`)* |
| **Gesamtexport (Excel)** | `Export\` | `[yy][MM][dd]-Gesamtexport.xlsx` *(sprachabhängig)* |
| **Handelsrouten** | `Route\` | `[yy][MM][dd]-[Hub3]-[Ziel3].rou` |

Beide Ordner liegen neben `P3Tool.exe` und sind in den Einstellungen wählbar.

**Routen-Dateien verwenden:** nach `Save\AutoRoute` im Spielordner kopieren (fehlt der Ordner, legt P3Tool ihn über „Routenordner des Spiels öffnen“ an), im Spiel den Konvoi wählen, den automatischen Handel (Waage) öffnen und die Route laden.

---

## Voraussetzungen & Nutzung

- **Laufzeit (nur beim Start über `dotnet run`):** .NET 8 SDK unter Windows 10/11.
- **Single-File-`.exe`:** Keine .NET-Installation nötig (`SelfContained=true`).
- Unterstützte Prozessnamen u. a.: `Patrician3`, `newPatrizier`, `Patrizier 2`, `Patrizier2`, `Patrician 3`.
- Läuft das Spiel mit Administratorrechten oder im Kompatibilitätsmodus für Windows XP, wird es nicht erkannt. Stattdessen den Kompatibilitätsmodus für Windows 7 einstellen; P3Tool weist selbst darauf hin.
- Falls der Spielprozess automatisch nicht erkannt wird, kann unter **Einstellungen → Verbindungsdiagnose & GameWorld-Fallback** das Erkennungs-Log geprüft oder die `GameWorld`-Adresse manuell (hex) eingegeben werden.

---

## Build, Start & Publish

```powershell
# WPF-Anwendung bauen und starten
dotnet build src\P3Tool\P3Tool.csproj
dotnet run --project src\P3Tool\P3Tool.csproj

# Diagnose-Hilfstool bauen (z. B. für Speicher-Probes/Diffs)
dotnet build src\Diagnostic\Diagnostic.csproj

# Rechenformeln prüfen (ohne laufendes Spiel)
dotnet run --project src\Tests\Tests.csproj

# Eigenständige Single-File-.exe erstellen (win-x64, self-contained)
dotnet publish src\P3Tool\P3Tool.csproj -p:PublishProfile=SingleFile
```

Die veröffentlichte `.exe` liegt danach unter:
`src\P3Tool\bin\Release\net8.0-windows\win-x64\publish\P3Tool.exe`

*(Hinweis: Das Profil [SingleFile.pubxml](src/P3Tool/Properties/PublishProfiles/SingleFile.pubxml) bündelt auch die CSV-Tabellen in die eine `.exe`.)*

---

## Projektstruktur

```text
src/
  P3Tool/                WPF-Hauptanwendung (ViewModels/, Services/, Calculation/, MainWindow.xaml)
  Diagnostic/            Gemeinsame Speicher-Klassen (GameData.cs, GameReader.cs, MemoryReader.cs) & CLI-Probes
  P3Tool/Texte/          Übersetzungen (de/en/fr), in die .exe eingebettet
  Tests/                 Prüfungen der Rechenformeln (ohne Zusatzpakete)
  DataExport/            CsvExporter.cs & Input_Data_Export_Form.csv
  WallBuildingReminder/  Mauerbau-Erinnerung (ReminderSoundMonitor, WallBuildingSchedule)
  TabelValues/           CSV-Referenztabellen (UTF-8 mit BOM, Semikolon, deutsches Zahlenformat)
Exports/                 Erzeugte CSV- und XLSX-Exporte
Route/                   Exportierte .rou-Handelsrouten
```

`GameData.cs`, `GameReader.cs`, `MemoryReader.cs`, `CsvExporter.cs` sowie die `WallBuildingReminder`-Dateien werden per `<Compile Include>` direkt in `P3Tool.csproj` eingebunden. Nach Änderungen an gemeinsamen Dateien immer beide Projekte bauen (`Diagnostic` und `P3Tool`).

---

## Weiterführende Dokumentation

- [ROADMAP.md](ROADMAP.md) – Entwicklungsstand und offene Erkundungsziele
- [PROJECT_NOTES.md](PROJECT_NOTES.md) – Speicher-Offsets, Datenstrukturen, Formeln und Dateiformate
- [SPIELVERSIONEN-VERGLEICH.md](SPIELVERSIONEN-VERGLEICH.md) – Unterschiede bekannter Spielversionen
- [AGENTS.md](AGENTS.md) – Hinweise und Invarianten für die Weiterentwicklung

---

## Bekannte Grenzen

- Erkannt werden Patrician 3 (GOG) englisch, französisch und deutsch (German Patch) sowie Patrizier II Gold (CBS), auch mit P3WideScreen oder ResChanger. Im Spiel geprüft sind Englisch (Original), Deutsch (German Patch mit ResChanger) und Französisch.
- Bei den Rechnern sind Kreditrisiko und Bestechung berechnet, aber **noch nicht mit der Spielanzeige abgeglichen** – siehe [ROADMAP.md](ROADMAP.md).
- Kirche, Kredite, Anteile, Wahlprognose, Stadtrat, Garnison, Waffenschmied und Landesfürst stammen aus dem Spielcode und sind ebenfalls noch nicht mit der Spielanzeige abgeglichen. Tägliche Importe und die nächste Gewürzlieferung liest P3Tool aus dem Spiel, andere einmalige Lieferungen leitet es selbst ab. Der empfohlene Pechvorrat ist aus dem Spielcode berechnet.
- Vor dem 26.12.2026 exportierte `.rou`-Routen lassen den Zielhalt aus und entladen dort nichts. Solche Routen neu exportieren oder den Halt im Spiel wieder einschalten.
- Lokale Konvoi- und Hub-Einstellungen werden unter `%LOCALAPPDATA%\P3Tool\convoy-settings.json` gespeichert.
- Der selbst aufgezeichnete Verlauf liegt je Partie unter `%LOCALAPPDATA%\P3Tool\Verlauf`.
