# AGENTS.md – Anweisungen für Coding-Agenten (P3Tool)

## Projekt-Überblick
P3Tool ist eine .NET-8-Lösung (C#) mit WPF-Hauptanwendung und Diagnose-Konsole. Sie liest
ausschließlich lesend den Speicher des Spiels Patrizier 2/P3 aus (`ReadProcessMemory`,
`PROCESS_VM_READ`). Das Tool schreibt **niemals** in den Prozessspeicher des Spiels.

Die vollständige Referenz (Speicher-Offsets, Formeln, Dateiformate) steht in
`PROJECT_NOTES.md` – bei jeder Arbeit an Speicherstrukturen, Berechnungslogik oder
Exportformaten zuerst dort nachschlagen. Weitere Kontexte: `ROADMAP.md`,
`SPIELVERSIONEN-VERGLEICH.md`.

## Build & Run
```powershell
dotnet build src\Diagnostic\Diagnostic.csproj   # Diagnose-Konsole
dotnet build src\P3Tool\P3Tool.csproj           # WPF-Anwendung
dotnet run --project src\Tests\Tests.csproj     # Rechenformeln prüfen (ohne Spiel)
dotnet run --project src\P3Tool\P3Tool.csproj   # WPF starten (benötigt laufendes Spiel)
dotnet run --project src\Diagnostic\Diagnostic.csproj   # Diagnosekonsole starten
```

Nützliche Diagnose-CLI-Befehle zum Verifizieren von Speicherlesungen:
```powershell
dotnet run --project src\Diagnostic\Diagnostic.csproj -- --town-money
dotnet run --project src\Diagnostic\Diagnostic.csproj -- --ship-list
dotnet run --project src\Diagnostic\Diagnostic.csproj -- --ship-probe "Schiffsname"
dotnet run --project src\Diagnostic\Diagnostic.csproj -- --year-probe
dotnet run --project src\Diagnostic\Diagnostic.csproj -- --raw-probe [Datenart [Suchtext]]
dotnet run --project src\Diagnostic\Diagnostic.csproj -- --money-probe <Spielergeld> <BürgermeisterstadtId> <Stadtgeld> <NiederlassungId> <Stadtgeld>
```

## Architektur (wichtig für Änderungen)
```
src/P3Tool/       WPF-Anwendung: ViewModels/, Services/, Calculation/, MainWindow.xaml
src/Diagnostic/   Konsole: Program.cs, GameReader.cs, MemoryReader.cs, GameData.cs
src/DataExport/   CsvExporter.cs (CSV-Export „Städte-Daten exportieren“)
src/WallBuildingReminder/  Mauerbau-Erinnerung (ReminderSoundMonitor, WallBuildingSchedule)
src/TabelValues/  CSV-Referenztabellen (Semikolon, deutsches Zahlenformat, UTF-8 mit BOM)
```

- `GameReader.cs`, `MemoryReader.cs` und `GameData.cs` werden per `<Compile Include>`
  **direkt in beide Projekte** eingebunden. Änderungen daran wirken auf WPF-App und
  Diagnose-Konsole zugleich – danach beide Projekte bauen.
- `src/Diagnostic/GameFields.txt` beschreibt jedes Byte der Spieldaten. Neue Erkenntnisse zu
  Offsets dort eintragen (Stand `g`, `c`, `v`, `o` ehrlich wählen); die Tests prüfen auf Lücken.
- Fachlogik liegt unter `src/P3Tool/Calculation/` als reine Klassen ohne WPF-Abhängigkeiten.

## Unveränderliche Invarianten
1. **Nur lesender_SPEICHERZUGRIFF.** Kein `WriteProcessMemory`, keine Spielmanipulation.
2. **RVA statt absoluter Adresse:** Effektive Adresse = ermittelte Modulbasis + RVA.
   Niemals die Modulbasis mit einer absoluten Adresse (z. B. `0x006DE4A0`) addieren.
   Die Basis-RVAs hängen vom Programmstand ab: nur über `GameBuild` (`GameData.cs`) nutzen,
   nie fest in den Lesecode schreiben. Englische Version: GameWorld `0x002DE4A0`, TownNames `0x002DDA00`, ShipsTable `0x002DD7A0`,
   OperationsBlock `0x002DF2F0`.
3. **Waren-Skalierung:** Rohwerte im Speicher durch warenabhängigen Faktor teilen
   (Last=2000, Fass=200, Stück=10; Details in `PROJECT_NOTES.md`, Abschnitt 4).
   1 Last = 10 Fässer.
4. **Prozessnamen:** Mehrere Schreibweisen unterstützen (`Patrician3`, `newPatrizier`,
   `Patrizier 2`, `Patrizier2` …).
5. **CSV-Dateien** in `src/TabelValues/`: UTF-8 mit BOM, Semikolon als Trenner,
   deutsches Zahlenformat (Komma als Dezimaltrenner) beibehalten.

## Konventionen
- Sprache: C# (.NET 8), deutsche Kommentare/Benennungen dürfen verwendet werden, im
  Code selbst englische Bezeichner bevorzugen.
- Sichtbare Texte nie fest einbauen: deutsch schreiben und mit `L.T`/`L.F` bzw. `{local:T '…'}`
  versehen, Englisch und Französisch in `src/P3Tool/Texte/` ergänzen (Spielbegriffe wie im
  Original). Die Tests melden fehlende Übersetzungen. Näheres in `PROJECT_NOTES.md`.
- 32-Bit-Spielprozess (x86): entsprechende Build-Einstellungen nicht ändern.
- Nach Änderungen an gemeinsam genutzten Dateien (`GameReader`, `MemoryReader`,
  `GameData`): beide `dotnet build`s ausführen.
- Neue Funktionen für den Nutzer gehören nur in P3Tool. Die Diagnose-Konsole wird nicht
  als eigenes Programm weiterentwickelt (`Start-Diagnose.bat` wurde entfernt); sie dient
  nur noch Agenten zur Speichererkundung über CLI-Befehle.
- Git (nur lokal, Branch `main`): Nach jedem fertigen und geprüften Schritt ohne Rückfrage
  einen Commit mit kurzer deutscher Beschreibung anlegen. Code nur committen, wenn beide
  Projekte bauen. Nichts hochladen und keine Stände verwerfen, ohne den Nutzer zu fragen.
- Die frühere Android-App wird nicht mehr beliefert. Der CSV-Export „Städte-Daten
  exportieren“ bleibt auf Wunsch des Nutzers trotzdem erhalten: nicht entfernen, aber
  auch nicht für die Android-App ausbauen.
