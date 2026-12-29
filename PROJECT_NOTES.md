# P3Tool – Technisches Gedächtnis & Dokumentation

Zentrale Wissensbasis für Architektur, Speicherstrukturen, Adressberechnungen, Formeln und Dateiformate von **P3Tool**.

---

## 1. Architektur & Technologie-Stack

### A. Kern-Architektur
* **Plattform:** C# .NET 8 (WPF für Benutzeroberfläche, Konsolen-App für Diagnose).
* **Zugriffsmethode:** Ausschließlich lesender Speicherzugriff (`ReadProcessMemory` aus `kernel32.dll` mit `PROCESS_VM_READ`). Das Tool schreibt zu keinem Zeitpunkt in den Prozessspeicher des Spiels.
* **Prozess-Erkennung:** Unterstützt unterschiedliche Prozessnamen (`Patrician3`, `newPatrizier`, `Patrizier 2`, `Patrizier2` etc.).

### B. Projekt- und Modulstruktur

```
P3Tool Solution
├── src/P3Tool/ (WPF-Anwendung, .NET 8)
│   ├── ViewModels/ (MainViewModel.cs mit .World, .Politics, .Balance, .Tasks, .Map; TownSupplySettings.cs, FilterOption.cs)
│   ├── Services/ (GamePollingService.cs, RouteFileExporter.cs, WorkbookExporter.cs, GameArchive.cs, GameImages.cs, Repositories)
│   ├── Calculation/ (SupplyCalculator.cs, GameFormulas.cs, TownRules.cs, ConsumptionTables.cs, DistanceMatrix.cs)
│   ├── ColumnChooser.cs (Spaltenauswahl; setzt je Tabelle die Vorlage `TableTemplate` aus App.xaml mit dem Knopf „Spalten…“; gespeichert in %LOCALAPPDATA%\P3Tool\table-columns.json), GameMap.cs (Seekarte mit Städten, Schiffen und Lieferungen)
│   └── Views (MainWindow.xaml, MainWindow.xaml.cs)
├── src/Diagnostic/ (Konsolenanwendung, .NET 8)
│   ├── Program.cs (Interaktives CLI-Tool & Diagnose-Befehle)
│   ├── GameReader.cs (Gemeinsam mit P3Tool genutzt via <Compile Include>)
│   ├── MemoryReader.cs (Gemeinsam mit P3Tool genutzt via <Compile Include>)
│   └── GameData.cs (Gemeinsam mit P3Tool genutzt via <Compile Include>)
├── src/DataExport/ (CsvExporter.cs für Android-Konvoiplaner)
├── src/WallBuildingReminder/ (ReminderSoundMonitor.cs, WallBuildingSchedule.cs)
└── src/TabelValues/ (Distances.csv, CitizenConsumption.csv, BusinessConsumption.csv etc.)
```

Das Repository gliedert sich im Detail in folgende Bereiche:

1. **`src/P3Tool/` (WPF-Hauptanwendung):**
   * `MainWindow.xaml` / `MainWindow.xaml.cs`: GUI mit Navigation (Hanse-Ansicht, Konvoiplaner, Schiffe, Einstellungen).
   * `ViewModels/MainViewModel.cs`: Aggregiert Live-Spieldaten, berechnet Tabellenanzeigen und Konvoibedarfe.
   * `ViewModels/TownSupplySettings.cs`: Einstellungsmodell je Stadt (Lagerzuordnung, Auslastung, Schiffstyp); die Zahl der Halte ist fest (`RouteFileExporter.StopCount` = 4).
   * `Services/GamePollingService.cs`: Steuerung der Speicherabfragen (Live-Modus 1s-Takt oder manuelle Aktualisierung).
   * `Services/RouteFileExporter.cs`: Erzeugung und Kompression von `.rou`-Handelsroutendateien.
   * `Services/ConsumptionTableRepository.cs` & `DistanceMatrixRepository.cs`: Laden der CSV-Referenzdaten.
   * `Calculation/`: Reine Fachlogik (`SupplyCalculator.cs`, `ConsumptionTables.cs`, `DistanceMatrix.cs`).

2. **`src/Diagnostic/` (Konsolenanwendung):**
   * `Program.cs`: Interaktives Diagnoseprogramm und CLI-Werkzeuge zur Speicherüberprüfung.
   * `GameReader.cs`: Liest Rohstrukturen aus dem Spielprozess (GameWorld, Towns, Schiffe, Betriebe).
   * `MemoryReader.cs`: Kapselt Win32-Speicherzugriffe (`OpenProcess`, `ReadProcessMemory`, `VirtualQueryEx`).
   * `GameData.cs`: Datenmodelle, Enums (`TownId`, `GoodId`, `BusinessId`) und Skalierungsfaktoren.
   * `GameFields.txt` / `GameFields.cs`: Feldkatalog, der jedes Byte aller Datensätze beschreibt, und die Darstellung der Werte.
   * `GameReader.Raw.cs`: Liest sämtliche Datensätze für den Datenbrowser; `RawDataProbe.cs` gibt sie in der Konsole aus.
   * *Hinweis:* `GameReader.cs`, `MemoryReader.cs` und `GameData.cs` werden per `<Compile Include>` auch direkt in `P3Tool` eingebunden.

3. **`src/DataExport/`:**
   * `CsvExporter.cs`: Exportiert Spieldaten in ein tabellarisches Format zur Weiterverarbeitung im externen Android-Konvoiplaner.

4. **`src/WallBuildingReminder/`:**
   * `ReminderSoundMonitor.cs` & `WallBuildingSchedule.cs`: Hintergrundüberwachung des Spieldatums mit akustischem Signal vor Mauerbau-Terminen.

5. **`src/TabelValues/`:**
   * CSV-Referenztabellen (UTF-8 mit BOM, Semikolon als Trenner, deutsches Zahlenformat):
     * `Distances.csv`: 40×40 Distanzmatrix (Fahrzeit Kraier bei 0 % Last in Tagen). Für die 25 Städte von Partie 1 aus den Seewegen des Spiels berechnet; die übrigen Werte sind alt und waren im Mittel 26 % zu lang. Im laufenden Spiel rechnet P3Tool nicht mit der Datei, sondern mit den Seewegen aus dem Speicher (Abschnitt 5.C).
     * `CitizenConsumption.csv`: Wöchentlicher Bürgerverbrauch je 1000 Einwohner (Arm, Wohlhabend, Reich).
     * `BusinessConsumption.csv`: Wöchentlicher Rohstoffverbrauch je Betriebstyp.
     * `BusinessCountFactor.csv`: Skalierungsfaktor nach Betriebsanzahl (Stufen 1, 3, 6, 9).
     * `InefficiencyFactor.csv`: Effizienzfaktoren für Betriebe.
     * `WinterProductionFactor.csv`: Winter-Produktionsmultiplikatoren.

---

## 2. Adress- und Zeiger-Arithmetik

### A. Adressberechnung (x86 / 32-Bit)
* **Standard-PE-Image-Base:** `0x00400000`
* **Cheat-Engine / Absolute Basisadresse (`GameWorld`):** `0x006DE4A0`
* **Relative Virtual Address (RVA):**
  $$\text{RVA} = \text{Absolute Adresse} - \text{Modulbasis} = \text{0x006DE4A0} - \text{0x00400000} = \text{0x002DE4A0}$$
* **Effektive Adresse im Code:**
  $$\text{Effektive Adresse} = \text{Ermittelte Modulbasis} + \text{0x002DE4A0}$$
  *(Niemals die Modulbasis mit der absoluten Adresse `0x006DE4A0` addieren!)*

---

## 3. Speicher-Layout (Memory Offsets)

### A. Basis-Offsets (RVA relativ zu `ModuleBase`)
**Programmstände:** Die Startadressen hängen vom Programmstand ab, der Aufbau der Strukturen ist gleich. `GameBuild` (`GameData.cs`) erkennt den Stand am Zeitstempel im PE-Kopf (`TimeDateStamp`, im Speicher bei `ModuleBase + e_lfanew + 8`):

| Programmstand | Zeitstempel | `GAME_WORLD` | `OPERATIONS_BLOCK` | `SELL_START_FACTOR` | `SHIPS_TABLE` | Verschiebung |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| Englisch (Original, WideScreen) | `0x3F544D3C` | `0x2DE4A0` | `0x2DF2F0` | `0x2DE43C` | `0x2DD7A0` | – |
| Deutsch (CBS, German Patch, ResChanger) | `0x3E1988D0` | `0x2DCA40` | `0x2DD890` | `0x2DC9DC` | `0x2DBD40` | alles `−0x1A60` |
| Französisch | `0x3F41F560` | `0x2FE528` | `0x2FF378` | `0x2FE4C4` | `0x2FD830` | `0x2DD628`–`0x2DDBC1`: `+0x20090`, `0x2DE3D8`–`0x2DFCD8`: `+0x20088` |

Ermittelt durch Vergleich der Codestellen, die auf die Adressen zugreifen. Im laufenden Spiel geprüft: Englisch (Original), Deutsch (German Patch mit ResChanger) und Französisch (gleicher Spielstand, gleiche Werte wie Deutsch). Bei unbekanntem Zeitstempel prüft P3Tool alle drei Adresssätze. Alle übrigen RVAs in diesem Dokument gelten für die englische Version.

| Bezeichner | Absolute Adresse | RVA | Beschreibung |
| :--- | :--- | :--- | :--- |
| `GAME_WORLD` | `0x006DE4A0` | `0x002DE4A0` | Hauptstruktur der Spielwelt |
| `TOWN_NAMES` | `0x006DDA00` | `0x002DDA00` | Array von Zeigern auf Stadtnamen |
| `SELL_START_FACTOR` | `0x006DE43C` | `0x002DE43C` | `f32`: Startfaktor des Verkaufspreises nach Schwierigkeitsgrad Handel (2,2 niedrig / 2,0 normal / 1,8 hoch) |
| `MALE_NAMES` | `0x006DDB48` | `0x002DDB48` | Zeiger auf die Liste männlicher Vornamen (nullterminierte Texte hintereinander) |
| `FEMALE_NAMES` | `0x006DDB4C` | `0x002DDB4C` | Zeiger auf die Liste weiblicher Vornamen |
| `FAMILY_NAMES` | `0x006DDB50` | `0x002DDB50` | Zeiger auf die Liste der Nachnamen |
| `SHIPS_TABLE` | `0x006DD7A0` | `0x002DD7A0` | Kopf der Schiffs-/Konvoitabelle (Header: `0xF8` Bytes) |
| `OPERATIONS_BLOCK` | `0x006DF2F0` | `0x002DF2F0` | Spieloperationen-Block |

---

### B. `GameWorld`-Struktur
| Offset | Typ | Beschreibung |
| :--- | :--- | :--- |
| `+0x00` | `u8` | Tag des Monats (1–31) |
| `+0x01` | `u8` | Monat im Spiel (0-basiert: 0 = Januar, 11 = Dezember) |
| `+0x08` | `u16` | Anzahl der **Kontorplätze** (Arraygröße, nicht die Zahl der Kontore; freie Plätze haben Besitzer-ID `0xFFFF`, siehe `CountUsedOffices`) |
| `+0x10` | `u16` | Anzahl Städte auf der Karte (z. B. 16, 24, 40) |
| `+0x14` | `u32` | Spielzeit-Rohwert (`GameTimeRaw`) |
| `+0x18` | `u8[40]` | Array der Stadt-IDs im Spiel |
| `+0x68` | `u32` | Zeiger auf das Städte-Array (`Towns base address`) |
| `+0x70` | `u32` | Zeiger auf den Betriebspool; `0`, solange noch niemand einen Betrieb besitzt (kein Lesefehler) |
| `+0x74` | `u32` | Zeiger auf das Kontore-Array (`Offices base address`) |
| `+0x78` | `u32` | Zeiger auf das Händler-Array (`Merchants base address`) |

#### Spielzeit- und Datumsformel
Aus dem Rohwert bei `GameWorld +0x14` (365 Tage/Jahr, 256 Einheiten/Tag):
* **Jahr:** `floor(rawTime / (365 * 256))`
* **Jahrestag (0-basiert):** `floor((rawTime % (365 * 256)) / 256)`
* **Tagesfortschritt:** `rawTime % 256`

---

### C. `Town`-Struktur (Größe: `0x9F8` = 2552 Bytes je Stadt)
Adresse von Stadt `i`: `townsBaseAddress + (i * 0x9F8)`

| Offset | Typ | Beschreibung |
| :--- | :--- | :--- |
| `+0x00` | `Storage` | Stadt-Warenlager (siehe Storage-Struktur) |
| `+0x2C1` | `u8` | Stadt-ID (`TownId` Enum 0..39) |
| `+0x2D4` | `i32` | Gesamtbevölkerung (`Citizens Total`) |
| `+0x2D8` | `i32` | Reiche Bürger (`Citizens Rich`) |
| `+0x2DC` | `i32` | Wohlhabende Bürger (`Citizens Wealthy`) |
| `+0x2E0` | `i32` | Arme Bürger (`Citizens Poor`) |
| `+0x2E4` | `i32` | Bettler (`Citizens Beggar`) |
| `+0x300` | `i16[3]` | **Zufriedenheit** der Reichen, Wohlhabenden, Armen (−40 bis 80; Lübeck 40 / 21 / 11 im Spiel bestätigt) |
| `+0x310` | `i32[24]` | Täglicher Bürgerverbrauch je Ware (Rohwerte) |
| `+0x490` | `i32[24]` | Produktionswerte je Ware (Vorzeichen `+`/`-` für Export) |
| `+0x4F0` | `i32[24][4]` | **Preisschwellen** t0..t3 je Ware (Rohmengen); Grundlage der Marktpreise |
| `+0x700` | `i32` | Stadtkasse / Geldbestand der Stadt |
| `+0x76D` | `u8` | Bit 0 = das Spiel bildet Preise für diese Stadt; ist es 0, liefert die Verkaufspreisfunktion 0 (Spielcode) |
| `+0x784` | `u16` | Index des ersten Kontors dieser Stadt |
| `+0x840` | `Facility[21]` | Facility-Einträge (je `0x10` Bytes; Typ bei `+0x06`); ab `+0x990` folgen andere Daten |

---

### D. `Storage`-Struktur
| Offset | Typ | Beschreibung |
| :--- | :--- | :--- |
| `+0x04` | `i32[24]` | Aktueller Warenbestand Rohwerte (`Wares`) |
| `+0x64` | `i32[24]` | Täglicher Gewerbeverbrauch Rohwerte (`Daily consumption businesses`) |
| `+0xC4` | `i32[24]` | Tägliche Stadtproduktion Rohwerte (`Daily production`) |

---

### E. Schiffspool & Schiffdatensätze
* **Kopfstruktur (`SHIPS_TABLE` bei RVA `0x002DD7A0`):**
  * `+0x04` (`u32`): Zeiger auf Schiffspool-Basisadresse
  * `+0x08` (`u32`): Zeiger auf Konvoipool-Basisadresse
  * `+0xF4` (`u16`): Gesamtzahl aller Schiffe im Spiel
  * `+0xF6` (`u16`): Gesamtzahl aller Konvois
* **Schiffdatensatz:** Größe `0x180` Bytes (384 Bytes). Adresse: `ShipPoolBase + shipIndex * 0x180`.

| Offset im Schiffdatensatz | Typ | Beschreibung |
| :--- | :--- | :--- |
| `+0x00` | `u16` | Unbekannt / Reserviert |
| `+0x04` | `u16` | **Next Ship in Chain** (Nächstes Schiff desselben Händlers; `0xFFFF` = Kettenende) |
| `+0x08` | `u16` | Konvoi-ID |
| `+0x0E` | `u8` | **Schiffstyp**: 0 Schnigge, 1 Kraier, 2 Kogge, 3 Holk |
| `+0x0F` | `u8` | **Ausbaustufe** (0 bis 2; P3Tool zeigt 1 bis 3 wie die Tippsammlung) |
| `+0x10` | `i32` | **Laderaum** (÷ 200 = Fass), Abzug für den Ausbau schon enthalten |
| `+0x14` / `+0x18` | `i32` | **Zustand**: Höchstwert / aktueller Wert |
| `+0x1C` | `i32` | **Karte-X Koordinate** (Rohwert; tatsächlicher Pixelwert: `raw >> 16`) |
| `+0x20` | `i32` | **Karte-Y Koordinate** (Rohwert; tatsächlicher Pixelwert: `raw >> 16`) |
| `+0x38` | `u8` | Zielstadt-Index |
| `+0x39` | `u8` | Letzter Stadt-Index (`0xFF` = keiner) |
| `+0x40` | `u16` | **Matrosen** an Bord (aus dem Wochenlohn dreier Schiffe bestätigt, siehe Kapitäne in Abschnitt F) |
| `+0x42` | `u16` | **Kapitän**: Nummer in der Personentabelle (Abschnitt F); `0xFFFF` = keiner |
| `+0x48` | `u32` | **Voraussichtliche Ankunft** im Spielzeitformat. Behält nach der Ankunft den alten Wert, daher nur bei Status `0x000F` und `0x0002` verwendet |
| `+0x54` | `i32[24]` | **Warenladung** (24 × i32 Rohwerte; Skalierungsfaktor anwenden) |
| `+0xB4` | `f32[24]` | Durchschnittlicher Einkaufspreis je Rohmenge (bei Computer-Händlern 0) |
| `+0x114` | `i32` | **Warenwert**: Einkaufswert der ganzen Ladung (nur Spieler; gegen Mengen × `+0xB4` an allen eigenen Schiffen geprüft) |
| `+0x118` | `i32` | Beladung mit Waren (Rohwert); bei Computerschiffen teils veraltet, P3Tool summiert deshalb `+0x54` |
| `+0x11C` | `i32` | Von Schiffswaffen, Entermessern und zusätzlichen Matrosen belegter Laderaum (Rohwert, ÷ 200 = Fass); Formel unten |
| `+0x134` | `u16` | Status-Rohwert (bekannte Zuordnungen siehe unten) |
| `+0x13C` | `u8[24]` | **Waffenplätze**: 0 kleine Blide, 1 kleines Werk, 2 große Blide, 3 großes Werk, 4 Bombarde, 5 Kanone, 6 zweiter Platz einer großen Waffe, 7 gesperrt, `0xFF` leer (Namen aus der deutschen Programmdatei) |
| `+0x154` | `i32` | **Entermesser** (Stück) |
| `+0x160` | `char[32]` | Schiffsname (Latin-1), endet am ersten Nullbyte; dahinter stehen bei umbenannten Schiffen Reste des alten Namens |

Typ, Stufe und Laderaum stimmen mit den Größen der Tippsammlung 2010 (S. 74 f.) überein, z. B. Kogge Stufe 3: 450 − 160 = 290 Fass. Prüfbefehl: `--captain-probe`. Das Spiel zeigt den Warenwert nicht direkt. Aus den dort auf ganze Zahlen gerundeten Durchschnittspreisen ergibt sich eine kleine Rundungsabweichung (Agasha 79.300 statt 79.275, Magdeburg 34.355 statt 34.339); P3Tool zeigt den genaueren gespeicherten Wert. Zustand in Prozent (abgerundet) und Laderaum sind an drei Schiffen (Agasha, Magdeburg, Bedig) im Spiel bestätigt.

**Belegter Laderaum (`+0x11C`) in Fass:** 5 je kleiner Waffe und Kanone, 10 je großer Waffe und Bombarde, 0,05 je Entermesser, 2 je Matrose über einer Grenze (Kraier 16, Holk 24, Kogge 30). Geht an allen 173 Schiffen genau auf und bestätigt damit Waffen und Entermesser. Bewaffnung, Entermesser und Ankunft vom Nutzer mit der Spielanzeige abgeglichen.

**Ankunft geprüft:** Zwei Aufnahmen im Abstand von 1,5 Spieltagen. Von 76 Schiffen auf See waren 14 der 16 mit abgelaufener Zeit im Hafen, von den übrigen 60 noch 54 unterwegs; die anderen sechs liefen bis zu 0,2 Tage früher ein. Ausnahmen: ein eigenes Schiff mit 0,3 Tagen Verspätung und eines, das seit Langem auf See liegt.

**Bekannte Schiff-Statuswerte (`+0x134`, `u16`):**
| Code | Bedeutung |
| :--- | :--- |
| `0x0000` | im Hafen geankert |
| `0x0001` | im Hafen Routen-Transaktion |
| `0x0002` | im Hafen stadtauswärts unterwegs |
| `0x0003` | im Hafen stadteinwärts unterwegs |
| `0x0004` | auf dem Weg in die Werft |
| `0x0005` | verlässt die Werft |
| `0x0006` | in Reparatur |
| `0x0007` | Ausbau in der Werft |
| `0x0008` | Auslieger |
| `0x0009`, `0x000A` | Hanseflotte (Kriegsschiffe reicher Händler) für eine Blockade, erzeugt ab `0x50AC40` *(Spielcode)* |
| `0x000C` | Schiff wartet auf seine Versteigerung, 14 bis 20 Tage (`0x4DA6E0`) *(Spielcode)* |
| `0x000D` | Schiff wird versteigert oder übergeben (`0x533A7D`) *(Spielcode)* |
| `0x000E` | im Bau |
| `0x000F` | auf See (unterwegs oder geankert) |
| `0x0011` | gesunken |
| `0x0012` | Pirat |
| `0x0013` | auf Expedition |
| `0x0014` | in Seekampf |
| `0x0010` | wird im Spielcode nie gesetzt |
| `0x0015` | Unwetter: Sturm, Eisberg oder Flaute werden als Schiffsdatensatz über die Karte bewegt (`0x5051E0`) *(Spielcode)* |
| `0x0016` | wie auf See |
| `0x00FF` | neuer Pirat |

---

### F. `Merchant`- & `Office`-Strukturen

#### 1. Händler (`Merchant`, Größe: `0x650` = 1616 Bytes)
* **Array-Basis:** Zeiger bei `GameWorld +0x78`; Adresse von Händler `i`: `merchantBase + i * 0x650`.
* **Spieler-Händlerindex:** Gespeichert im Operations-Block bei `0x002DF2F0 + 0x924` (u32; im Testlauf: `36`).

Wesentliche Offsets im Händlerdatensatz (eigene Verifikation + P3-Insights-Doku):

| Offset | Typ | Beschreibung |
| :--- | :--- | :--- |
| `+0x00` | `i32` | **Geldbestand / Gold** des Händlers (bei Spieler-Index 36 bestätigt an Array-Offset `+0xE340 = 36 * 0x650`) |
| `+0x0C` | `u16` | **First Office Index** (Index des ersten Kontors; `0xFFFF` = keines) |
| `+0x0E` | `u16` | **First Ship Index** (Index des ersten Schiffs; `0xFFFF` = keines) |
| `+0x10` | `u32` | **Geburtsdatum** im Spielzeitformat (Umrechnung: `GameTime`) |
| `+0x19` | `u8` | **Heimatstadt-Index** des Händlers |
| `+0x1A` | `u8` | Geschlecht (`1` = männlich) |
| `+0x1C` / `+0x1D` | `u8` | Nummer von Vor- und Nachname in den Namenslisten des Spiels (0-basiert; an Spieler und K. Hakonson geprüft) |
| `+0x27` | `u8` | **Porträt des Ehepartners** (Nummer in `scripts\Gesichter.ini`; `0xFF` = keins); bestimmt den Bonus `+0x32`, siehe „Heirat“ |
| `+0x28` | `u32` | **Geburtsdatum des Ehepartners** im Spielzeitformat; `0xFFFFFFFF` = nicht verheiratet |
| `+0x2C` | `u32` | **Hochzeitsdatum** im Spielzeitformat (Partie 1: 18.06.1301, im Spiel bestätigt) |
| `+0x30` | `u8` | Vorname des Ehepartners: Bit 7 = weiblich, untere 7 Bit = Nummer in der Vornamenliste (`0x8A` = 10 = Berta; siehe Personentabelle) |
| `+0x1F` | `u8` | Matrosen-Ruf |
| `+0x31` | `u8` | Heimatstadt-Index des Ehepartners |
| `+0x32` | `u8` | Ansehensbonus des Ehepartners (0–2, Computer-Händler bis 3); zählt nur in der Heimatstadt |
| `+0x34` | `u16` | Nummer des jüngsten Kindes in der Personentabelle; `0xFFFF` = keine Kinder |
| `+0x36` | `u8` | **Anzahl Kinder** (Partie 1: 4; nur ein Beispiel) |
| `+0x37` | `u8` | Zahl der erfüllten Eldermann-Aufgaben (Partie 1: 13) |
| `+0xE4` | `char*` | **Zeiger auf Nachname** (nullterminierter Latin-1/ANSI-String im Spielspeicher) |
| `+0xE8` | `char*` | **Zeiger auf Vorname** (nullterminierter Latin-1/ANSI-String im Spielspeicher) |
| `+0xF0` | `u8[40]` | Matrosen-Pools je Stadt |
| `+0x118` | `u8` | `0` = Kontor wird im Spiel nicht angezeigt, sonst `1` (Bedeutung im Detail offen) |
| `+0x11C` | struct[40] | Lokale Ruf-Komponenten je Stadt (Klasse 25) |
| `+0x2FC` | `f32[40]` | Letzte Ruf-Werte je Stadt |
| `+0x39C` | `u8[40]` | **Ränge** je Stadt |
| `+0x3C4` | `f32[40]` | Alte Ruf-Werte je Stadt |
| `+0x464` | `f32` | Basis-Ruffaktor |
| `+0x46C` | `i32` | **Firmenwert** |
| `+0x470` | `i32` | **Firmen-Kapazität** |
| `+0x4B8` | `i32` | Kürzliche Kassenentnahmen |
| `+0x4BC` | `i32` | Kürzliche Spenden |
| `+0x5A8` | `i32[20]` | Letzte Automatikauftrags-Preise |

**Namensauflösung (`ResolveMerchantName` in `GameReader.cs`):**
1. `u32`-Zeiger bei `Merchant[i] + 0xE4` (Nachname) und `+0xE8` (Vorname) lesen.
2. Das `char*` **dereferenzieren**: Der String liegt an der Zieladresse des Zeigers (nullterminiert, Latin-1). Direkter lesender Zugriff auf `+0xE4`/`+0xE8` liefert nur Adressfragmente (die hier sichtbare Falle).
3. Plausibilitätsprüfung des Zeigers: `0x00400000 … 0x7FFFFFFF`; Strings mit Steuerzeichen (`< 0x20`) verwerfen.

Quelle der Struct-Felder: P3-Insights-Doku (`p3modding.github.io`, Kapitel „Merchants", Struct `merchant`, `sizeof = 0x650`); Geld, Kontor-/Schiffketten und der Spielerindex sind eigenständig gegen Testläufe verifiziert.

#### 2. Händler → Schiffe Zuordnungslogik
Die Händler-ID steht **nicht** im Schiffsdatensatz selbst, sondern wird über die Händlerkette aufgelöst:
1. Für Händler `i` (0 bis 255) wird `firstShipIndex` bei `Merchant[i] + 0x0E` gelesen.
2. Der Händlerslot wird validiert: `firstOfficeIndex < officesCount` und `Office[firstOfficeIndex * 0x44C + 0x2C4] == i`.
3. Wenn gültig und `firstShipIndex != 0xFFFF`, gehört dieses Schiff Händler `i`.
4. Folge `Ship[currentShipIndex] + 0x04` (`Next Ship in Chain`), bis `0xFFFF` erreicht ist.

#### 3. Kontor (`Office`, Größe: `0x44C` = 1100 Bytes)
* `+0x00`: `Storage`-Struktur des Kontors (Warenbestand, Verbrauch, Produktion)
* `+0x2C4` (`u16`): **Händler-ID / Besitzer** (Index des besitzenden Händlers)
* `+0x2C8` (`u16`): Nächstes Kontor desselben Händlers
* `+0x2CA` (`u16`): Nächstes Kontor in derselben Stadt
* `+0x2CC` (`u16`): **Kopfindex der Betriebskette** des Spielers in dieser Stadt
* Alle weiteren Felder (Verwalteranweisungen, Abrechnung, Mieter, Lagerraum): Abschnitt 3.M

---

**Gegenprobe (`--merchant-list`, ein Spielstand, 08.08.):** 37 Händler (IDs 0–36, Spieler 36), 128 Kontorplätze, davon 99 vergeben. Händlerkette (`Merchant +0x0C`, `Office +0x2C8`) und Stadtkette (`Town +0x784`, `Office +0x2CA`) liefern für alle Händler dieselben Kontore. IDs 0–23 haben je ein Kontor in ihrer Heimatstadt, IDs 24–35 je 3–6 Kontore.

**Abgleich mit der Spielanzeige (vom Nutzer, Lübeck und Memel sowie einzelne Händler):** Namen und Kontore stimmen, außer dass das Spiel den Händler 9 (S. Kinski) in Lübeck nicht anzeigt. Das passende Merkmal ist `Merchant +0x118` (`u8`): `0` bei allen IDs 0–23, `1` bei IDs 24–36. P3Tool führt Händler mit `0` als „Ohne sichtbares Kontor“; sichtbar sind damit 75 der 99 Kontore. Im Spiel bestätigt in Lübeck (Kinski) und Hamburg (Wallenstein); die genaue Bedeutung des Bytes ist offen.

**Zweiter Spielstand (andere Partie, 12.07.1345, 24 Städte):** gleicher Aufbau: IDs 0–23 mit `+0x118 = 0`, IDs 24–35 Gegner, Spieler ID 36; 64 Kontorplätze, 37 vergeben, 13 sichtbar, beide Ketten stimmen überein. In Lübeck mit der Spielanzeige abgeglichen (nur B. König und der Spieler).

**Geburtsdatum (`Merchant +0x10`):** In Partie 2 ergibt der Rohwert `123736576` den 28.03.1324, Alter 21; beides stimmt mit der Spielanzeige überein. Bei IDs 0–23 steht je Partie überall derselbe Wert.

**Familie (Partie 1, 08.08.1307):** Berta, geboren am 16.06.1283, 24 Jahre, aus Brügge, 4 Kinder: Datum, Alter, Stadt und Kinderzahl stimmen mit der Spielanzeige überein. Kinder laut „Personal letters“: Adriane (30.04.1302), Adriane (04.02.1303), Theresia (01.12.1303), Adriane (27.09.1304), alles Töchter. Sie stehen in der Personentabelle (nächster Abschnitt). Der unverheiratete Zustand ist an den KI-Händlern und am Spieler der Partie 2 (Georg Stromberg, keine Frau, keine Kinder) geprüft.

**Personentabelle (Kinder):** Zeiger bei RVA `0x002DD7A0` (erstes Feld im Kopf der Schiffstabelle), je Eintrag `0x10` Bytes:

| Offset | Typ | Beschreibung |
| :--- | :--- | :--- |
| `+0x00` | `u16` | Nächstälteres Geschwister; `0xFFFF` = Kettenende |
| `+0x02` | `u8` | Vorname: Bit 7 = weiblich, untere 7 Bit = Nummer in der Vornamenliste |
| `+0x03` | `u8` | Nummer des Nachnamens |
| `+0x04` | `u32` | Geburtsdatum im Spielzeitformat |

Nummern hinter dem Listenende (Frauenliste: 80 Namen, Werte bis 127 möglich) zeigt das Spiel als ersten Namen an; daher heißen drei der vier Töchter Adriane. Alle vier Kinder der Partie 1 stimmen mit den „Personal letters“ überein. Söhne sind mangels Beispiel ungeprüft (angenommen: Bit 7 = 0, Männerliste).

**Familien der Computer-Händler (Partie 1):** Alle sind unverheiratet und kinderlos. IDs 24–35 haben eigene Geburtsdaten; IDs 0–23 tragen alle dasselbe Platzhalter-Datum, P3Tool zeigt dort „—“.

**Kapitäne:** Sie stehen in derselben Personentabelle (Anzahl der Plätze: `u16` bei Kopf `+0xF2`). Vor-, Nachname und Geburtsdatum wie bei den Kindern, zusätzlich:

| Offset | Typ | Beschreibung |
| :--- | :--- | :--- |
| `+0x09` / `+0x0A` / `+0x0B` | `u8` | Navigation, Handel, Kampf: 0 bis 250 Punkte, je 50 Punkte eine Stufe (0 bis 5). Das Spiel zeigt die Reihenfolge Handel, Navigation, Kampf und rundet ab (1,9 → 1) |
| `+0x0C` | `u16` | Tageslohn des Kapitäns |
| `+0x0F` | `u8` | Händler-ID beim Spieler (`36`), sonst `0xFF` |

Nachnamenliste: Zeiger bei Schiffstabelle `+0x3B0` (0-basiert, rund 0x540 Bytes). An allen 37 Händlern der Partie 1 geprüft (`Merchant +0x1D` gegen den Namen über `+0xE4`). Prüfbefehl: `--captain-probe`. 

**Wochenlohn:** Das Spiel zeigt Kapitän und Matrosen zusammen: `7 × (Tageslohn Kapitän + 2 × Matrosen)`. Genau bestätigt an 03 Schnell-da (33, 5 Matrosen: 301), 22 Kogge Boje (28, 45: 826) und 21 Kogge Agasha (19, 45: 763). Ohne Kapitän ist einer der Matrosen Steuermann mit doppeltem Lohn: `7 × 2 × (Matrosen + 1)`; bestätigt an 24 KoggeStralsund (45 Matrosen: 644) und durch die Tippsammlung 2010, S. 21. Bei Schiffen ohne Matrosen ist der Lohn 0 (vom Nutzer bestätigt). Getestet nur mit der englischen Version. Bei gesunkenen Schiffen zeigt P3Tool keinen Kapitän.

### G. `Business`- & `Facility`-Strukturen

#### 1. Spieler-Betriebe (`Business`, Größe: `0x14` = 20 Bytes)
Die Betriebe des Spielers je Stadt werden als verkettete Liste ausgehend von `Office +0x2CC` gelesen.

| Offset | Typ | Beschreibung |
| :--- | :--- | :--- |
| `+0x06` | `u8` | **Betriebstyp** (`BusinessId` Enum `0x00` bis `0x14`) |
| `+0x07` | `u8` | **Stadtindex** |
| `+0x08` | `u16` | **Next Business in Chain** (Nächster Betriebsindex; `0xFFFF` = Kettenende) |
| `+0x04` | `u16` | **Beschäftigte** (gerade besetzte Stellen) |
| `+0x0A` | `u16` | Arbeitsplätze (Feld 1) |
| `+0x0C` | `u16` | **Arbeitsplätze** (Feld 2; Anzeige „Arbeitsplätze“, für Betriebszählung genutzt: 30 MA/Betrieb, Ziegelei & Pech 15 MA) |
| `+0x0E` | `u16` | Arbeitsplätze (Feld 3). P3Tool zeigt statt der drei Felder nur noch Beschäftigte und Arbeitsplätze |
| `+0x10` | `f32` | Marker / Auslastungsfaktor (z. B. `0.6`; kein Aktivitätsfilter) |

#### 2. Städtische Facilities (`Facility`, Größe: `0x10` = 16 Bytes)
In der Stadt-Struktur ab Offset `+0x840` liegen 21 feste Facility-Einträge:
* `+0x06` (`u8`): Facility-Typ / Gewerbetyp (`0x00` bis `0x14`)
* `+0x08` (`i16`): Effizienz (`1024` = 100 %, `768` = 75 %, `0` = in der Stadt nicht vorhanden)
* `+0x04` (`u16`): vermutlich Mitarbeiter der städtischen Betriebe (die Mengen unten sind dazu proportional)
* `+0x00`: weiterer Faktor, Bedeutung offen (Fischer: `942` bei 100 %, `706` bei 75 %)
* Beschreiben städtische Produktivitäts- und Effizienzgrundlagen (nicht die Anzahl der Spielerbetriebe).

**Tran/Fischer (geprüft mit `--facility-probe`, ein Spielstand, 25 Städte, 08.08.):**
* Jeder Typ kommt je Stadt genau einmal vor; beim Einlesen wird nichts überschrieben. Einen eigenen Tran-Eintrag gibt es nicht.
* Alle fünf Städte mit Tranproduktion (Ripen, Bergen, Oslo, Aalborg, Stockholm) haben beim Fischer `768`, alle sechs reinen Fischstädte `1024`.
* Rohwerte pro Tag und Wert aus `+0x04`: Fisch 61,3 → 46,0, Salzverbrauch 12,26 → 9,18, Hanfverbrauch 6,12 → 4,58 (jeweils 75 %). Der Effizienzwert gilt also auch für den Rohstoffverbrauch der Fischer.
* **Tran ist effizient** (Spielanzeige in Bergen, vom Nutzer abgelesen). Der Fischer-Wert `768` betrifft Fisch, nicht Tran. Tran liegt in allen fünf Städten gleich bei 27,0; `GetWareProductionMarker` liefert deshalb für Tran immer `+`, sobald die Stadt Tran herstellt. Eine Stadt mit ineffizientem Tran ist nicht bekannt und würde so nicht erkannt.

---

### H. Marktpreise (berechnet, nicht gespeichert)
Umsetzung: `MarketPrice` in `GameData.cs`; Prüfbefehl `--market-probe "Lübeck"`. Das Spiel berechnet jeden Preis aus Bestand und Preisschwellen:

$$\text{Preis} = \text{Grundpreis} \cdot \sum_i \text{Menge}_i \cdot (m_i - v_i \cdot \text{Lage}_i)$$

`Lage` ist die mittlere Position (0..1) der gehandelten Menge im Abschnitt, abgerundet wird am Ende. Kauf: Bestand sinkt um die Menge, Verkauf: Bestand steigt.

| Abschnitt | Kauf m / v | Verkauf m / v |
| :--- | :--- | :--- |
| 0 .. t0 | 4,0 / 2,5 | d / (d − 1,4) |
| t0 .. t1 | 1,5 / 0,5 | 1,4 / 0,4 |
| t1 .. t2 | 1,0 / 0,2 | 1,0 / 0,3 |
| t2 .. t3 | 0,8 / 0,2 | 0,7 / 0,2 |
| über t3 | 0,6 | 0,5 |

`d` = `SELL_START_FACTOR`. Grundpreise je Rohmenge (Spieltabelle bei `0x00673A18`) stehen in `MarketPrice`; Waffen werden nicht berechnet.

**Geprüft (Partie 1, Lübeck, 08.08.1307, d = 2,2):** alle 20 Waren stimmen in Kauf- und Verkaufspreis genau mit der Spielanzeige überein (Menge 1). Andere Städte und Schwierigkeitsgrade sind nicht abgeglichen. Quelle der Formel: P3-Insights-Doku (`p3modding.github.io`, Kapitel „Ware Prices“); Offset der Schwellen und Adresse von `d` selbst ermittelt.

---

### I. Bürgerzufriedenheit
Umsetzung: `CitizenSatisfaction` in `GameData.cs`. Stufen: ab 30 sehr glücklich, ab 20 glücklich, ab 10 sehr zufrieden, ab 1 zufrieden, ab −10 unzufrieden, darunter verärgert. Alle sechs Stufen im Spiel bestätigt (Lübeck, Bremen, Memel, 08.08.1307).

„Fehlt am meisten“ ist eine Schätzung: Eine Ware bringt je Gruppe ihr volles Gewicht, wenn zwei Wochenbedarfe lagern, und zieht darunter bis zum gleichen Betrag ab. Als Wochenbedarf nimmt P3Tool nur den Bürgerverbrauch; ob das Spiel die Betriebe mitzählt, sagt die Doku nicht.

### J. Politik, Termine, Stadtausbau, Kneipen und Autorouten
Umsetzung: `GameReader.World.cs` (`ReadWorld`) und `WorldData.cs`; Prüfbefehl `--world-probe`. Quellen: P3-Insights-Doku und Spielcode der englischen Ausgabe. **Stand:** in Partie 1 (10.08.1307) widerspruchsfrei gelesen, im Spiel an Stichproben bestätigt: Eldermann, Bürgermeister, Wahltermine, Kopfsteuer, Brunnen, Reparaturhäfen, Kapitäne in Kneipen (Handel, Navigation, Kampf), Beschäftigte und Baupreis Schnigge (08.08.1307: 9.671; am 10.08. rechnerisch 9.673, weil der Auslastungsaufschlag von 31,9 auf 33,4 stieg). Ebenso bestätigt: Hanseaufträge, Verwalterstufe und -kosten, Rang, Firmenwert, Auslieger, Stadtausbau, Belegung, Reisender. Laderaum und Ladung zweier Konvoischiffe (290 und 320 Fass) ebenfalls. Rathaus-Aushänge, Erlass des Landesfürsten, Handelsmengen-Rechner sowie Preis, Termin, Gäste und Warenverbrauch eines Festes auch. Kreditangebote, ein Ausfall und eine Pfändung ebenfalls. **Noch nicht abgeglichen:** Bestechung. Für Deutsch und Französisch sind die Startadressen eingetragen, dort aber nicht ausprobiert.

**Welt (`GameWorld`):** `+0x0A` (`u16`) Händleranzahl, `+0x8D` / `+0x8E` Eldermann (Hansevorsitzender).

**Stadt (`Town`):**

| Offset | Bedeutung |
| :--- | :--- |
| `+0x2C6`, `+0x6F4`, `+0x6F8` | Steuern: Kopfsteuersatz und letzte Sondersteuer |
| `+0x2C8` (`u32`) | Ereignisse als Bits: `0x01` Flussstadt, `0x08` Pest, `0x10` Belagerung, `0x200` Hafenblockade, `0x400` Boykott, `0x800` Piratenangriff, `0x1000` Hungersnot, `0x8000` Feuer, `0x4000000` Hafen zugefroren |
| `+0x2F8` (`u16[3]`) | Wohnraum für Reiche, Wohlhabende, Arme (Kapazität, nicht Belegung) |
| `+0x6F1` (`u8`) | Bürgermeister (Händler-ID). Ab der Händleranzahl ein Ratsherr mit Nummer `i = (0xFF − ID) & 3`: Vorname `+0x6D4[i]`, Nachname `+0x6D8[i]`. Auch `0xFF` ist ein gültiger Ratsherr (Nummer 0). „Stadtherr“ (englisch „Town Manager“) heißt das Amt nur, wenn `(+0x2C8 & 0xE0) = 0` und die ID kleiner als die Händleranzahl ist (Memel). Spielcode `0x5B7B99`, `0x5E333A` |
| `+0x75C`, `+0x776` | Gebäudeliste und Anzahl, je 8 Byte: x, y, Besitzer, Art, nächster Eintrag; freie Plätze `+0x760`, im Bau `+0x762`, offene Mauerteile `+0x766` |
| `+0x76C` | Bauwerke als Bits |
| `+0x789`, `+0x790` / `+0x792` | Brunnen, gebaute Straßen / Straßen gesamt |
| `+0x810`, `+0x818`, `+0x824`, `+0x828` | Werft: Bauerfahrung (Beschäftigte: `+0x854`), Auslastungsaufschlag, Qualitätsstufe je Schiffstyp, Zusatzpunkte |
| `+0x82C` bis `+0x83F` | Kneipengäste; Kette der Kapitäne und Piraten ab `+0x82E` (Personentabelle; den Piratennamen zeigt das Spiel nicht). Reisender: `+0x834` Zielstadt, `+0x836` (`u16`) Bezahlung, `+0x838` (`u32`) Ankunft bis; bestätigt an Ripen (2.214 bis 17.08.1307) |
| `+0x994` | Auslieger (Schiffsnummer) |

Die Betriebszahl je Stadt aus der Gebäudeliste stimmt mit dem Betriebspool in 126 Fällen überein; die eine Abweichung ist ein Betrieb im Bau.

**Händler (`Merchant`):** `+0x1F` Ruf bei Matrosen, `+0xF0` Matrosen je Stadt (anheuerbar ist höchstens Bettler − 1), `+0x2FC` Ansehen je Stadt, `+0x39C` Rang je Stadt, `+0x46C` Firmenwert. Der Matrosen-Ruf ist im Spiel nicht sichtbar; er fällt laut Doku auf 0, wenn ein Kapitän entlassen wird, dann leeren sich auch die Matrosen je Stadt (am 09.08.1307 so beobachtet).

**Kontorverwalter:** `Office +0x2F2` ist die Nummer in der Personentabelle (Aufbau wie bei Kapitänen). Das Spiel zeigt weder Name noch Alter noch drei Fähigkeiten, sondern nur eine **Stufe = Handelspunkte / 50 + 1** (1 bis 5). Tageskosten = Tageslohn + `Office +0x2D2` (Anzahl eigener Betriebe, je 1 Goldstück; `+0x2D4` Wohnhäuser). **Wachen:** `+0x2C7` (`u8`), je 10 Goldstücke am Tag (Nutzer: Lübeck 4, Hamburg 3). **Mietlager:** Bestand aller 24 Waren (`+0x04`) + `+0x2E8` − eigener Lagerraum (`+0x2EC`, Last), aufgerundet auf Last, 1 Goldstück je Last und Tag. Für die Anzeige (`0x005DCAE7`) rundet das Spiel vorher jede Ware auf ganze Last bzw. Fass ab; so ergibt Lübeck am 09.08.1307 genau die vom Nutzer genannten 7.435 (Hamburg 85, Nutzer 84). Weitere Wochenbeträge als Paar laufende/letzte Woche: `+0x418` Mieteinnahmen, `+0x420` Kontorhandel, `+0x428` Löhne samt Wachen, `+0x438` Grundsteuer, `+0x440` Sonstiges. `+0x430` laufende Woche, `+0x434` **Vorwoche = Anzeige im Spiel**. Bestätigt: Lübeck Stufe 5, 1.225; Hamburg Stufe 5, 805; Bergen Stufe 2, 310 (Lohnerhöhung mitten in der Woche).

**Hanseaufträge (Termin-Art `0x32`), Daten ab `+8`:** `+0` Frist, `+4` Art, `+5` Händler (`0xFF` = frei), `+7` angenommen, ab `+8` Einzelheiten. Arten: 0 Stadtgründung (`+12` Stadt-ID, 1.000 Einwohner), 1 Landweg (`+8`, `+9` Städte, `+10` Entfernungswert), 2 Pirat, 3 Piratennest, 4 Notversorgung (`+8` Einwohnerziel, `+10` Stadt). **Art 5 = hinfällig**, das Spiel blendet sie aus. Bei freien Aufträgen ist die gespeicherte Frist bedeutungslos, außer bei der Stadtgründung: Bei der Annahme (Spielcode `0x004EBF54`) setzt das Spiel heute + 30 Tage (Pirat, Nest), + 365 (Notversorgung) bzw. + Wert × 1,5 + 20 (Landweg), und das Einwohnerziel auf (Einwohner + 2.000), auf Hunderter abgerundet. Alle fünf am 08.08.1307 vom Nutzer bestätigt. Vor der Annahme nennt das Spiel nur die Region.

**Terminliste:** RVA Schiffstabelle − `0x64`; `+0` Zeiger, `+8` Anfang, `+0xC` Größe. Eintrag `0x18` Byte: Zeitpunkt, `+4` nächster, `+6` Art, `+8` Daten. Arten: 1 Kredit, 2 Bürgermeisterwahl, 5 Ermittlung, 7 Fest, `0x12` Expedition, `0x15` Hochzeit, `0x20` Eldermannwahl, `0x2E` Ratssitzung, `0x32` Hanseauftrag, `0x35` Hafen eisfrei.

**Expedition (Termin-Art `0x12`), Daten ab `+8`:** `+0` (`u16`) Konvoi, `+2` (`u16`) Stand, `+4` (`u32`) Abfahrt. Beim Auslaufen (`0x005029F0`) ist der Stand `0xFFFF` und der Termin sofort fällig; der erste Durchlauf (`0x004E6A54`) berechnet die ganze Reisedauer und setzt den Stand auf 4. Dann ist der Termin der **Tag der Rückkehr** auf die Seekarte (`0x00502B20`; Schiffsstatus wieder `0x0F`, Ort am Kartenrand), danach fahren die Schiffe noch zum Hafen. Verluste entscheiden sich erst am Rückkehrtag. Partie 1: Abfahrt 24.06.1307, Rückkehr 04.12.1307 berechnet; am 20.12. waren die Schiffe zurück. Die 60 Fass Eisenwaren der „31 Kog Malmö“ waren danach nicht mehr an Bord (vom Nutzer bestätigt), die 33 Fass Salz schon; Grund siehe Abschnitt L, „Übersee-Orte“.

Neue Hanseaufträge legt das Spiel in Schüben an; dazwischen kann die Liste kurz leer sein (13.10. und 15.11.1307 leer, 16.11.1307 wieder vier Aufträge).

**Rathaus-Aushänge:** `GameWorld +0x90`, 7 Einträge zu 12 Byte, in allen Städten dieselben: `+0` Stadt (Listenplatz; ungültig = leer), `+1` Ware, `+2` Art (0 Preisgarantie, sonst Lieferprämie), `+3` Menge (Last bzw. Fass), `+4` (`u32`) Frist, `+8` (`i32`) Preis je Einheit. Anzeige im Spielcode ab `0x005E1010`; bei der Prämie zeigt das Spiel Menge × Preis als Festpreis. **Erlass des Landesfürsten** (achter Aushang, je Stadt): Zeiger bei `GameWorld +0xDD0`, Satzgröße `0x1024` je Stadt, `+0x1010` bis zu vier Waren (`0xFF` = Ende). Dass `+0xDD0` auch in der deutschen und französischen Ausgabe gilt, folgt nur aus dem gleichen Abstand der Nachbarblöcke.

**Autorouten:** Tabelle bei RVA Schiffstabelle − `0x78` (Anzahl `+2`, Zeiger `+4`). Je Halt 220 Byte wie in der `.rou`-Datei: nächster Halt, `+2` Stadt, `+3` Kennzeichen als Bits (1 Reparatur, 4 Start, 8 auslassen), `+4` Warenreihenfolge, `+0x1C` Preise, `+0x7C` Mengen. Schiff: `+0x132` aktueller Halt, `+0x136` Bit 0 = Autoroute aktiv, `+0x08` Konvoi.

**Kennzeichen `0x09` im früheren Routen-Export:** Bis zum 26.12.2026 schrieb der Konvoiplaner den Zielhalt mit `0x09` (Reparatur + auslassen). Der Nutzer hat an „44 KönigDerMeere“ (Halt Bergen) bestätigt, dass der Halt im Spiel deaktiviert ist und die Route damit nutzlos war. Seitdem schreibt der Export `0x00`; `src/Tests` prüft die Kennzeichen. Ältere `.rou`-Dateien sind weiterhin betroffen.

**Schiffe, weitere Felder:**

| Stelle | Bedeutung |
| :--- | :--- |
| `Ship +0x00` (`u8`) | Händler-ID (die Zuordnung in Abschnitt F.2 nutzt bisher die Händlerkette) |
| `Ship +0x3E` (`i16`) | Wartung, **nicht** der Zustand (`+0x18`) und kein Reparaturauftrag. Drei Aufnahmen über 2,3 Spieltage: sinkt auf See langsam (auch unter 0), steigt bei Reparatur (Status `0x0006`) in Schritten von 256 und endet bei 1792 (7 × 256), zwischendurch auch darüber. Steigt auch beim bloßen Liegen im Hafen (ein Schiff beobachtet: 1674 → 1792 bei unverändert 67 % Zustand); alle 28 durchgehend liegenden Schiffe stehen auf 1792. Gegenbeispiel: 99 % Zustand bei Wartung 625. **Wirkung:** Schaden im Seekampf (`Wert >> 8`) und längere Liegezeit auf Autorouten: Steht der Wert beim Halt unter 512, bleibt das Schiff `1280 − Wert` Zeiteinheiten (bis rund 5 Tage) länger im Hafen (`0x5189F1`). Er sinkt auf See um 1 je 32 Einheiten und steigt im Hafen nach einem Tag um 1 je Einheit bis 1792 |

**Aktualisierung der Oberfläche:** WPF ordnet auch die Tabellen unsichtbarer Seiten neu an. `MainViewModel.UpdateSnapshot` aktualisiert deshalb nur die offene Seite (`UpdatePage`), die übrigen beim Öffnen und vor dem Export. Gemessen je Aktualisierung: vorher rund 1,3 bis 1,9 s, jetzt etwa 0,1 bis 0,35 s. Neue Seiten dort eintragen.

### K. Formeln der Rechner
Umsetzung: `src/P3Tool/Calculation/GameFormulas.cs`; geprüft mit `src/Tests` gegen die Doku. Im Spiel bestätigt: Handelsmenge und Festpreis.

* **Schwund** (Spielcode `0x00528630`): täglich `Überhang × 1,6 × Tagesverbrauch / t3` für Bestand über t1; nur ohne Eigenproduktion, nicht bei Belagerung.
* **Pfändung** (`0x53EEC0`, Brief `0x79`, `LoanSeizure.cs`): Beim Ausfall wird schon beim Vergeben ein Byte 51–128 gewürfelt (niedrigstes Byte des Vergabedatums). Wert = Rückzahlung × (256 − Byte) / 256. Über 20.000 entsteht ein neuer Kraier, über 15.000 eine neue Schnigge (Laderaum nach der Werftstufe der Stadt zum Zeitpunkt der Pfändung, `0x52A8D0`), abgezogen werden 20.000 bzw. 15.000. Für den Rest zwei von drei Waren je Ranggruppe (`0x673B38`; Auswahl (Stadt + Tag im Jahr) mod 3), auf das Schiff oder ins Kontor, was übrig bleibt in bar. Zustand des Schiffs = (Zeit mod 32) / 32. Ansehen in der Stadt −0,00005 × Rückzahlung auf den abklingenden Anteil, beim Erlassen ebenso viel dazu (`0x4F9280`). Frist: zehn Tage nach Fälligkeit. Am 21.09.1308 im Spiel bestätigt: Kredit über 26.486 mit Byte 68 fiel am 20.09.1308 wie vorhergesagt aus, die Pfändung (Wert 19.450) brachte eine Schnigge mit 19 Last in Bremen, Zustand 56 % (18/32), voll mit 19 Last Holz.
* **Schreibweise (vom Nutzer festgelegt):** In P3Tool steht in allen Sprachen kein Leerzeichen zwischen Zahl und Prozentzeichen; nur der Datenbrowser bleibt unverändert.
* **Anzeigefehler nur der englischen Version** (deutsche und französische zeigen den Tag laut Nutzer richtig)**:** Die Liste der vergebenen Kredite beim Lender („to be payed off by …“, `0x5B4D16` bis `0x5B4DA2`) gibt als Tag die Monatsnummer aus. Monat und Jahr stimmen, der Tag nicht: Ein am 17.05.1309 fälliger Kredit steht dort als „5. May 1309“ (vom Nutzer gesehen). Abgerechnet wird zum gespeicherten Termin, den P3Tool zeigt.
* **Vom Nutzer bestätigt:** Gewürzlieferung in Köln (28.09.1308), Tag der Bürgermeisterwahl in Danzig (13.10.1308), Pfändung des am 17.05.1309 fälligen Kredits, Zeile zum geöffneten Kreditgesuch.
* **Kreditbüro-Fenster** (`GameBuild.LoanWindowRva`, `ReadOpenLoanOffer`, alle drei Programmstände gleich): Gesuche ab `+0xF5C`, je 16 Bytes wie beim Kredit-Termin (`+0` Rückzahlung, `+5` Rang, `+8` Betrag, `+0xA` Wochen, `+0xB` Ausfallbyte, `+0xF` unteres Halbbyte Zinsstufe). `+0xFC8` Ansicht (−1 geschlossen, 2 Gesuche, 9 Zinsstufe wählen, 10 vergeben), `+0xFCC` Stadt, `+0xFD8` gewähltes Gesuch. In der Liste würfelt das Spiel ständig neu (`0x51D160`), in Ansicht 9 nur bei geänderter Zinsstufe; beim Vergeben wird der Eintrag übernommen. Anzeige am offenen Fenster vom Nutzer bestätigt (englische Version, 21.09.1308).
* **Kredit:** sichere Rückzahlung 5.000 (Krämer) bis 30.000 in Schritten von 5.000 je Rang; darüber steigt das Ausfallrisiko je angefangene 1.250 um 75/1024. Im Spielcode (`0x0051D395`) bestätigt: Maßgeblich sind nur Rückzahlungsbetrag und Rang. Der Zins wirkt über den Betrag (Zinseszins je Woche, höchstens 65.000), die Zinsstufe selbst geht nicht ein. Der Wurf wird bei jeder Änderung der Zinsstufe wiederholt; ein Kredit an einen Spieler fällt hier nie aus.
* **Bestechung:** `500 × (4 × Rangfaktor + 16 bis 26)`, Rangfaktoren 0, 1, 2, 3, 5, 7, 10, 15; beim zweiten Mal doppelt. Es zählt der Rang des Bestechenden in seiner Heimatstadt (Spielcode 0x00529E20), nicht der Ratsherr und nicht die Stadt des Badhauses.
* **Ratsherren im Badhaus** (Spielcode 0x005A08F8, Anzeige P3Tool: Stadt-Übersicht „Rat und Wahl“, Städte-Vergleich „Politik“, Hinweis „Anklage“): Das Spiel würfelt nur beim Betreten, je Ratsherr mit 7 %, und nur wenn der gespeicherte Zeitpunkt der Stadt vor jetzt liegt. Beim Verlassen wird er auf jetzt + 256 (ein Tag) gesetzt, auch nach einem zu frühen Besuch. Die Werte stehen nicht im Spielstand, sondern im Fensterobjekt: Zeiger bei `GameBuild.BathHouseRva` (Festkalender − 0x80; engl. 0x2E54C8, dt. 0x2E3A68, frz. 0x305550), darin je Stadtindex `+0xAC` (u8, Bit 0 immer 1, Bits 1–4 = Ratsherr 1–4 da) und `+0xD4` (u32, Zeitpunkt der nächsten Auslosung), je 40 Plätze. Beim Anlegen des Fensters stehen alle Zeitpunkte auf jetzt + 256. In der englischen Fassung im laufenden Spiel gelesen; Adressen der anderen Fassungen nur aus den Programmdateien.
* **Fest:** Gäste = Einwohner × (39 + Ansehen, höchstens 99) %; Rohbedarf je Gast doppelt so hoch wie 3 Getreide, 2 Fleisch, 2 Fisch, 2 Bier, 1 Honig, 2 Wein, bei Hungersnot vierfach. Preis der Spielleute = Einwohner / 2 + 100 (Spielcode `0x005BB295`; Lübeck 27.12.1307: 4.379). Festtag = heute + 2 × (Einwohner mod 11 + 5) Tage, also 10 bis 30 (`0x005BACA5`). Diesen Vorlauf berechnet das Spiel schon beim Anlegen des Dialogs und merkt ihn sich; mit der heutigen Einwohnerzahl nachgerechnet passt er daher nicht (Lübeck: 20 Tage statt 10 oder 12). Den gemerkten Wert liest die Stadt-Übersicht aus (Abschnitt L, „Festvorlauf“); der Rechner nennt nur die Spanne. **Im Spiel bestätigt** (Lübeck, 30.01.1308, englische Version): 7.669 Einwohner, Ansehen 94,4, vorhergesagt und angezeigt 7.592 Gäste; aus dem Kontor verschwanden in einem Schritt genau 23 Last Getreide, 16 Last Fleisch, 16 Last Fisch, 152 Fass Bier, 76 Fass Honig und 152 Fass Wein. Eine Belagerung der Stadt und die Rücklage des Kontorverwalters ändern daran nichts. Zeitpunkt wie im Termin (`122227067`, gegen 11:30 Uhr).
* **Schiffbau** (Spielcode `0x0052B2C0`): Materialreihenfolge Holz, Tuch, Eisenwaren, Hanf, Pech; Preis = Grundpreis + Aufschlag nach Baupunkten + Auslastungsaufschlag + fehlendes Material zum Kaufpreis.
* **Hinweise zu Waren:** „Mangel“ = Vorrat unter einem Wochenverbrauch, „Preis hoch“ = Bestand unter t0, „Überschuss“ = Schwund größer 0. Diese Grenzen sind selbst gewählt.

### L. Spielwissen vom 27.12.2026
Umsetzung: `GameReader.Details.cs`, `WorldDetails.cs`, Regeln in `src/P3Tool/Calculation/TownRules.cs` (geprüft mit `src/Tests`). Quelle ist der Spielcode der englischen Ausgabe, gelesen in Partie 1 am 30.12.1307. **Mit der Spielanzeige noch nicht abgeglichen**, wenn nicht anders vermerkt. Genaue Formeln stehen im Code.

**Schwierigkeitsgrad:** Zeiger bei RVA englisch `0x2CC3E8`, deutsch `0x2CBA30`, französisch `0x2CC408`; Byte `+0x16` = 0 bis 2.

**Kirche (`Town +0x794`, 16 Byte):** `+0` Geldspenden für die Armen (−100 je Tag), `+4` gesammeltes Ausbaugeld, `+8` Tage seit dem letzten Ausbau, `+0xC`/`D`/`E` eingelagert Holz, Eisenwaren, Ziegel, `+0xF` Ausbaustufe 0 bis 3. Kosten 20.000 + 10.000·d, 40.000 + 15.000·d, 60.000 + 20.000·d mit d = `GameWorld +0x8C`. Baustoffe je Stufe: Holz 20/20/30, Eisenwaren 20/20/30, Ziegel 50/50/60. **Ablauf** (`0x4FE420`, `0x4FE877`): Ist das Geld voll, holt die Kirche täglich Holz, Eisenwaren und Ziegel kostenlos vom Markt, aber nur, was über der halben ersten Preisschwelle (`Town +0x4F0 + 16 × Ware`) liegt; Teilmengen werden eingelagert. Sind alle drei vollständig, steigt die Stufe sofort, der Bau beginnt, Geld, Baustoffe und Tage gehen auf 0. Im Spiel bestätigt (Bergen, März 1308): Holz und Eisenwaren sofort eingelagert, Baubeginn etwa einen Tag nach dem Verkauf der angezeigten 68 Last Ziegel, danach Geld und Baustoffe 0. In den ersten 100 Tagen danach nimmt sie keine Ausbauspende an, ebenso wenig bei vollem Betrag. Laut Code wird bei einer zu hohen Spende der ganze Betrag abgezogen, aber nur bis zur Obergrenze gezählt. Im Bau = Gebäudeart `0x1F` in der Baukette.

**Armenspeisung:** Getreide, Fleisch, Fisch, Bier, Wein. Punkte = Verkaufswert der Spende / ((int)√(Einwohner × Zufriedenheit der Armen / 18) + 8), Wein wird dabei wie Salz bewertet. Unter 10 „dankbar“, ab 10 „großzügig“, ab 50 „überaus großzügig“. Bei negativer Zufriedenheit liefert die Wurzel (`0x63AAE4`) einen ungültigen Wert, die Umwandlung (`0x639C28`) macht daraus 0: Der Teiler ist dann 8, eine Spende im Wert von 80 bzw. 400 Goldstücken genügt (im Spiel bestätigt: Lübeck, 1 Last Fisch gilt als großzügig). Ab 50 Punkten setzt das Spiel Bit `0x800000` in `Town +0x2C8`. Unter 10 Punkten bleibt die Spende ohne Wirkung.

**Kredite:** laufende Kredite sind Termine der Art `0x01` (`+0` Rückzahlung, `+4` Vergabe, niedrigstes Byte davon ≠ 0 = Kredit fällt aus, `+8` Gläubiger, `+9` Schuldner, `+0xA` Zins in Promille bzw. 0 nach dem ersten Termin, `+0xB` Wochen, `+0xC` Stadt, `+0xD` Rang, `+0xE`/`+0xF` Name; Handler `0x4DB4E0`; Zuordnung am selbst vergebenen Kredit über 26.486 bestätigt, dessen Ausfall wie berechnet vermerkt ist). Angebote: aufnehmbar `Town +0x9C6`, vergebbar `Town +0x9D8` (in jeder Stadt; Fenster `0x5B5E90` und Ausführung `0x539DC0` prüfen nur Bargeld ≥ Betrag, weder Heimatstadt noch Rang oder Ansehen; fünf Zinsstufen 0–4 in `+0xFED` des Fensters), je 3 × 6 Byte: Rang, Vorname, Nachname, Wochen, `u16` Grundbetrag. `Merchant +0x1E` ≠ 0 schlechte Zahlungsmoral, `+0x498` Schulden. **Firmenanteile:** Termine der Art `0x18` (`+0` letzter Verkauf, `+8` Firma, `+9` Inhaber oder `0xFF` = Markt, `+0xA` Prozent, `+0xB` handelbar); der Termin ist die nächste Dividende. Verkaufspreis der eigenen Firma = Prozent × (Firmenwert / 100, abgerundet), im Spiel bestätigt (15 % = 4.592.370); bei fremden Firmen kommt je Prozent 1 hinzu.

**Landesfürst (Block wie bei den Erlassen, `0x1024` je Stadt):** `+0` letzte Belagerung, `+0x1010` Wunschwaren, `+0x1014` Monate in Folge gesucht, `+0x1018` Wohlwollen (0 bis `0x4FFF`), `+0x101B` = `0xFF` ohne Bedeutung, `+0x101C` Lieferverträge, `+0x1020` Warenkredite (nicht gelesen, Aufbau offen). **Niedriges Wohlwollen führt zur Belagerung.** Es sinkt täglich; Geldgeschenke und Warenlieferungen heben es, eine geplatzte Lieferung senkt es um 410. Menge je Vertragslieferung: 10 bis 100 Last oder 50 bis 500 Fass, Schrittweite wie die kleinste Menge (`0x5F25A0`, `0x5F2868`; 10 und 100 Last im Spiel bestätigt). Preise und übrige Angaben vom Nutzer im Spiel bestätigt.

**Eldermannwahl** (Vorhersage vom Nutzer bestätigt; `AldermanForecast.cs`; Spielcode `0x529700` Bewerber, `0x4DBBD0` Auszählung, `0x53AA10` Stimme des Spielers, Anzeige in der Übersicht): vier Bewerber. Den ersten Platz hat zunächst der Amtsinhaber; dann kommen die Städte mit Rat und ohne Händler als Bürgermeister (je 200 Punkte, größere Stadt zuerst), dann Händler aus Ratsstädten mit mindestens 4 Hanseaufträgen und mehr Punkten als ein Bewerber. Auch ein Amtsinhaber unter 200 Punkten fällt so heraus. Punkte der Händler (`0x4F73D0`): 2 × fester Teil des Ansehens + über alle Städte die Anteile aus Handel und, in Städten mit Rat oder Kontor (`+0x2C8` & `0xC0`), die bleibenden und abklingenden. Stimmgewicht: Händler = Punkte; Stadt = 200 × (Einwohner − Abzug) / (größte − Abzug), Abzug = halbe kleinste Bewerberstadt. 38 Stimmen abzüglich der Stimmen menschlicher Spieler (Ratsherr und Patrizier 1, Bürgermeister 2, Eldermann 3) und der Bestochenen werden danach verteilt (abgerundet). **Im Spiel bestätigt** am 25.07.1308: Köln 12, Rostock 8, Stettin 7, Hamburg 6; der Spieler (158 Punkte) verlor das Amt ohne anzutreten.

**Bürgermeisterwahl:** vier Bewerber, 120 Stimmen, Grundlage Ansehen, dazu 3 je bestochenem Ratsherrn. Fehlt Bit `0x40` in `+0x2C8`, hat die Kontor- oder Faktoreistadt keinen Rat und keine Wahl; einen Bürgermeister hat sie trotzdem (`+0x6F1` = `0xFF` steht für Ratsherr 0, frühere Fassungen von P3Tool zeigten hier fälschlich keinen). Am 30.12.1307 waren das Edinburgh, Scarborough, London, Brügge, Groningen, Ripen, Bergen, Oslo, Aalborg, Malmö, Ladoga und Nowgorod.

**Stadtrat (Auswertung ab `0x4E9C80`):** Abstimmung 14 Tage nach dem Antrag; fällt sie auf eine Sitzung der Hanse (± 1 Tag), zwei Tage nach dieser. Beim Mauerantrag zählt der Anteil fertiger Straßen (`0x4FAC70`). **Stimmen des Spielers** (`0x53B0D0`): Rang in dieser Stadt Ratsherr 1, Patrizier und Bürgermeister 2, Eldermann 3; seine bestochenen Ratsherren stimmen mit ihm. Beides zählt nur, wenn er in der Sitzung abstimmt. Im Spiel geprüft: Lübeck, 20.02.1308, Sondersteuer 71.000, Spieler Eldermann, keine Bestechung: 12 zu 10 wie vorhergesagt; Kopfsteuer 1 → 12 % am 22.02.1308 12 zu 10; Rostock, Stadtmauer am 09.03.1308 18 zu 4; Rostock, Stadtwache 30 → 40 am 11.03.1308 während einer Belagerung 20 zu 2. **Belagerung:** Beim Antrag auf Stadtwache zählen dann nur die Einwohner doppelt: `512 − 203 × genehmigte Größe + 2 × Einwohner` (`0x4E9D1E`), es zählt die Lage am Tag der Sitzung. Der Brief `6B` nennt Betrag oder Steuersätze (zwei Bytes), Neinstimmen, Jastimmen und Antragsart; er taugt daher zum Nachprüfen alter Sitzungen. Bei den Hansesitzungen (`0x53AA10`) zählt der Rang der Heimatstadt: bis Patrizier 1, Bürgermeister 2, Eldermann 3.

**Garnison:** `Town +0x998` je ein Byte Stadtwachen, Bogenschützen, Armbrustschützen, Musketiere; `+0x99C` in Ausbildung; `+0x9A0` genehmigte Größe; `+0x835` unbezahlter Sold. Sold je Tag 33, 26, 40, 46. Eine feste Obergrenze gibt es nicht; entscheidend ist die Zustimmung des Rats.

**Stadtmauer und Verteidigung (Gebäudeliste):** Mauerteile Arten `0x36` bis `0x38`, Besitzerkennung `0xFF`/`0xFE`/`0xFD` = Ring 1/2/3. Mehrere Ringe können zugleich im Bau sein. Je Ring 6 Torgeschütze (`0x32`/`0x33`) und 3 Pechnasen (`0x34`/`0x35`); Hafentürme `0x30`/`0x31`, freie Plätze `Town +0x7C4`. **Landhandel** ist nur zwischen sieben festen Stadtpaaren möglich (`OverlandRoutes`).

**Beitrag zur Stadtmauer** (`0x5235A6`–`0x5237A3`, `WallContribution`): Der Bauauftrag für ein Mauerteil (`0x522C70`, nicht während einer Belagerung) rechnet ab, sobald kein offenes Teil mehr übrig ist (`+0x766`), also beim Beginn des letzten Teils; ab dann gilt die neue Stufe und der alte Ring verschwindet (Malmö: bezahlt bei 2 Teilen im Bau). Ist kein Händler Bürgermeister (`Town +0x6F1` ≥ Händleranzahl), zahlt jeder Händler mit Kontor für jedes eigene fertige Gebäude (Ketten `Office +0x2CE` und `+0x2D0`) `Tabelle[Art] × 100`. Tabelle englisch absolut `0x672B78`, in den deutschen Dateien an Stelle `0x270B78`, 57 Byte, in allen Fassungen gleich. Obergrenze je Händler: Punkte `Town +0x786` × 50.000. Der Betrag wird ein Kredit mit Frist 20 Tage (`+0x1400`) und fließt sofort als Sondersteuer in die Stadtkasse (`0x529F90`, Art 2). Brief `2F` nennt ihn in Hundertern. Geprüft (alle genau): Malmö 18.02.1308 62.000 (9 Gebäude), Aalborg 113.000, Groningen 109.000. Lübeck und Rostock sind wegen späterer Bauten nicht nachrechenbar. Die 50.000 der Tippsammlung passen zur Obergrenze mit 1 Punkt; das ist nicht im Spiel erprobt.

**Seekampf (nur aus dem Code gelesen):** Verwaltung `0x6E55D0` (Zeiger je Kampf, Anzahl `+0x404`). Der Kampfstart `0x605420` legt Schiffe, Aufstellung und Zufall an, bevor das Fenster „selbst kämpfen / Kapitän“ erscheint; die Antwort setzt in `0x60FEC9` nur `+0x5D + Partei` und `+0xAC8` (1 = automatisch). Auch ohne Spieler wird der Kampf Schritt für Schritt durchgerechnet (`0x606CC0`), es gibt keine Kurzformel. Eigener Zufallsgenerator `0x60D259` (Stand `+0xADC`): `x = 0xA205B063 − x × 0x44BF19B3`, dann um 1 Bit nach rechts gedreht; Startwert ist der Mittelpunkt beider Schiffe (x + y × 65536). `rand()` dient im Kampf, soweit geprüft, nur Geräuschen und Bildeffekten. `+0x670`/`+0x671` vermutlich Windrichtung und -stärke. Offen: ob die Schrittweite (Parameter von `0x606CC0`) vom Spieltempo abhängt und so den Ausgang ändert.

**Waffenschmied:** `Town +0x124` 6 × `i32` (Teiler 1000, 1000, 2000, 2000, 2000, 1000), Entermesser `+0x2BC`; Handwaffen sind die Waren 20 bis 23.

**Produktion und Verbrauch:** `Town +0x64`/`+0xC4` enthalten nur die stadteigenen Betriebe; die der Händler stehen je Kontor an denselben Stellen. Winter (Dezember bis Februar): Bürger brauchen 20 % mehr Holz und Felle, Getreide × 0,667, Honig, Wein und Hanf × 0,5.

**Stadtkasse:** Marktkäufe laufen nicht über die Stadtkasse. Eine leere Kasse verursacht daher keinen Warenmangel, sie trifft Sold, Mauerbau und Auslieger. **Monatsabrechnung:** `Town +0x704` (dieser Monat) und `+0x730` (letzter Monat), je 11 × `i32`: 0 Kopfsteuer, 1 Grundsteuer, 2 Sondersteuer, 3 Spenden, 4 weitere Einnahme (fehlt im Spielfenster), 5 Stadtwache, 6 Mauern und Türme, 7 Auslieger, 8 Belagerungen, 9 Entnahmen, 10 Sonstiges. Buchung `0x529F90`, Anzeige „Town Coffers“ `0x5E84F7`; die Kasse von Lübeck änderte sich über drei Tage genau um den gebuchten Sold.

**Festvorlauf:** Zeiger bei RVA englisch `0x2E5548`, deutsch `0x2E3AE8`, französisch `0x3055D0`, `+0x298` → `u32` je Stadt; Festtag = heute + Wert. Damit ist der Tag vor der Ankündigung bekannt (Lübeck 20 Tage, 16.01.1308 vom Nutzer bestätigt).

**Übersee-Orte:** ab `GameWorld +0xB10`, 15 × `0x2C` Byte. Waren, die ein Ort ankauft, verkauft die Expedition dort von selbst, der Erlös landet in der Expeditionskasse. Ort 13 kauft Eisenwaren. Das erklärt die fehlenden 60 Fass der „31 Kog Malmö“; Salz kauft er nicht.

**Piraten in Sicht:** `Ship +0x50`/`+0x52` eigener Schiffe mit Status `0x0F` oder `0x16` nennen das gesichtete Schiff; Pirat = Status `0x12`.

**Importe:** Die täglichen Importe einer Stadt stehen ab `Town +0x9B4` (Abschnitt 3.O). Die nächste Gewürzlieferung steht im Termin `00` (Abschnitt 3.O). Andere einmalige Lieferungen leitet P3Tool ab: Ware, die in der ganzen Hanse niemand herstellt, mit einem Bestand über t3. **Pechvorrat:** 40 Fass je Stadt, Herleitung in Abschnitt 3.N.

**Seekarte:** `navdata\nav_matrix.dat` in `p2arch0*.cpr` (oder lose): `u16` Breite 640, `u16` Höhe 472, dann je Zelle 0 = Wasser, 1 = Land. Zelle = (Kartenwert − 66) / 3,54. Aufbau der Archive siehe `GameArchive.cs`.

**Bilder der Seekarte** (im selben Archiv; P3Tool lädt sie aus dem Spielordner und liefert sie nicht mit): `images\Vollansichtskarte.bmp` (2400 × 1800, Kartenwerte sind direkt Bildpunkte, gemalter Rahmen 66). Städte: `images\p_global_stadt01.tga`, 26 × 26 je Symbol, Zeilen ohne Kontor (rot), Heimatstadt (blau), mit eigenem Kontor (rot, blauer Kern); Spalten normal, unter der Maus, gedrückt; linke obere Ecke aus `scripts\StadtDaten.ini`. Schiffe: `images\Schiffe\page_m<Typ>01.tga`, 4 × 4 Bilder zu 52 × 56, Bild = `Ship +0x01` (22,5° je Schritt, Kurs = (Wert − 5) × 22,5°, an allen fahrenden Schiffen von Partie 1 geprüft), mittig auf der Position. Wappen: `images\Schiffe\schiffmarker01.tga`, weiß, wird eingefärbt (`0x44CD65`): schwarz bei Status `0x12`, ungültigem Besitzer oder falscher Flagge (`+0x15C`) eines fremden Schiffs; gelb bei Status `0x16`; eigenes blau; Computer-Händler weiß; anderer Mitspieler rot. Eigene Wappen stehen links, alle anderen rechts oben am Schiff. Im Wappen steht die Zahl der Schiffe des Konvois; Autoroute (`+0x136` Bit 0) ergibt einen waagerechten Strich (Farbe `C8C800`, dunkles Gelb). Waren: `images\Ereignisse\Ware_fehlt.bmp`, 5 × 4 Symbole zu 20 × 20 in Warenreihenfolge.

**Versionsnummer:** `<Version>` in `src/P3Tool/P3Tool.csproj`; P3Tool zeigt sie unter dem Programmnamen und auf der Seite „Über P3Tool“ (mit Credits nach dem Vorbild der Android-App).

**Sprachen (Deutsch, Englisch, Französisch):**
* Schlüssel ist immer der deutsche Text. Im Code `L.T("…")`, mit eingesetzten Werten `L.F($"… {wert:N0} …")`, in XAML `{local:T '…'}`. `L` liegt in `src/Diagnostic/Localization.cs`, weil auch die gemeinsamen Klassen Texte liefern; die Diagnose-Konsole bleibt deutsch.
* Übersetzungen: `src/P3Tool/Texte/Spiel.txt` (Bezeichnungen aus den Textdateien der drei Spielversionen), `Oberflaeche.txt` und `Datenbrowser.txt`. Je Eintrag die Zeilen `de:`, `en:`, `fr:`; `\n` = Zeilenumbruch, `\s` = Leerzeichen am Rand. `src/Tests/TextKeys.cs` meldet fehlende, doppelte und unbenutzte Einträge sowie falsche Platzhalter.
* Wahl beim Start (`Services/AppLanguage.cs`): `--language`, Einstellung, laufendes Spiel (`GameBuild.Language` nach Zeitstempel der Programmdatei), zuletzt erkannte Spielsprache, Windows-Sprache, sonst Englisch. Ein Wechsel startet P3Tool neu und zeigt wieder dieselbe Seite.
* Gespeicherte Einstellungen und `ColumnChooser.Title` enthalten den deutschen Schlüssel (`L.Original`), damit sie nach einem Sprachwechsel gelten.
* Zahlen folgen der gewählten Sprache; Datum wie im Spiel über `FormatDate`. Der CSV-Export der Städte-Daten und die `.rou`-Dateien sind sprachunabhängig.

### M. Kontor, Abrechnungen, Verlauf und Ereignisse (Nachtrag 27.12.2026)
Quelle: Spielcode der englischen Ausgabe und sechs Aufnahmen von Partie 1. **Mit der Spielanzeige noch nicht abgeglichen.** Im Programm: Stadt-Übersicht, Reiter „Kontor“ und „Stadtkasse“.

**Kontor (`Office`):**
| Offset | Bedeutung |
| :--- | :--- |
| `+0x00` / `+0x02` (`u16`) | ≠ 0: Betrieben fehlten Rohstoffe (laufende / letzte Woche) |
| `+0x13C` | Verlauf der Herstellung, je Ware 8 × `u16` |
| `+0x2C6`, `+0x2C7` (`u8`) | Stadtindex, Wachen |
| `+0x2CE`, `+0x2D2`, `+0x2D4` (`u16`) | erstes eigenes Gebäude, Betriebe, Wohnhäuser |
| `+0x2D6` | Bits: 1 Verwalter handelt, 2 Art des Einkaufs, `0x10` Computer-Kontor |
| `+0x2D8` / `+0x2DE` (`u16[3]`), `+0x2E4` (`u8[3]`) | Mietplätze, Mieter, Miethöhe 0 bis 4; je Reiche, Wohlhabende, Arme |
| `+0x2E8`, `+0x2EC`, `+0x2EE`, `+0x2F0` | Waffenlager, eigener Lagerraum in Last (50, je Lagerhaus + 200), im Bau, Resttage |
| `+0x2F2` (`u16`) | Verwalter (Personentabelle) |
| `+0x2F4` (`i32[24]`) | **Anweisung an den Verwalter:** positiv = Verkauf ab diesem Preis, negativ = Kauf bis zu diesem Preis, 0 = nichts |
| `+0x354` (`i32[24]`) | Menge (Rohwert): Rücklage beim Verkauf, Ziel beim Kauf |
| `+0x3B4` (`u32`) | Bit je Ware: Konvois bekommen die Rücklage nicht (`0x500EC0`) |
| `+0x3B8` (`f32[24]`) | durchschnittliche Kosten je Rohmenge |
| `+0x418` … `+0x444` | je diese / letzte Woche: `418` Miete, `420` Kontorhandel (Ausgabe positiv), `428` Löhne, `430` Verwalter, `438` Grundsteuer, `440` Sonstiges |
| `+0x448`, `+0x44A` (`u16`) | Beschäftigte und Arbeitsplätze mit Wachen und Verwalter |

Die Anzeige der Verwalteranweisungen stimmt laut Nutzer mit dem Spiel überein. Gegenprobe: Bei den Kaufanweisungen der 25 Spielerkontore liegt der Bestand meist genau auf der angewiesenen Menge. Ausführung `0x4FF780`, Setzen `0x53D5C0`, Wochenwechsel `0x5006F0`, Anzeige `0x5DC2C0`.

**Mit der Spielanzeige bestätigt (27.12.1307):** Kontor Lübeck, Vorwoche 82.434 und Prognose 64.099; Stadtkasse Memel 181.263, seit 1. Dezember +5.808. Das Spiel zieht in der Kontorsumme den Lohn des Verwalters nicht ab (mit ihm 81.209). Prognose = bisherige Beträge ÷ gebuchte Tage (ganzzahlig) × 7, siehe `OfficeWeek.GetForecast`.

**Kontor bauen** (`0x47AC72`): Rang in der Stadt mindestens 1 (Händler; Ansehen 7 und Firmenwert 100.000) oder selbst Bürgermeister.

**Ansehen (`Merchant +0x2FC`):** Summe aus Auslieger (+1), Mietern × Miethöhe × 0,003, Beschäftigten × 0,01, Laderaum / 100.000 (höchstens 5) + Firmenwert × 0,00001 (höchstens 5), Ehepartner (nur Heimatstadt), sozialem Anteil, Handel und Gebäuden. **Fest** (`0x4E23A4`): Eine Ware reicht, wenn der Kontorbestand mindestens Gäste × Grundbedarf beträgt. 0 bis 1 ausreichende Ware −1, 2 bis 3 +0,5, 4 bis 5 +1, 6 +1,5 auf den sozialen Anteil (`Merchant +0x120 + 12 × Stadt`), der täglich auf 99 % sinkt. Ab 2 Waren merkt sich die Stadt den Tag in `Town +0x2D0`.

**Händler, Abrechnung (je Woche / Tag):** `+0x480`/`484` Löhne, `488`/`48C` Miete, `490`/`494` Schiffslohn, `4A8`/`4A4` Grundsteuer, `4D0`/`4CC` Lagermiete. Tageswerte: `498` Zinsen und Kredite, `49C`/`4A0` Verkauf/Einkauf außerhalb des Markts, `4AC` Reparaturen, `4B0`/`4B4` Warenverkauf/-einkauf, `4B8` Entnahmen, `4BC` Spenden, `4C0` Bau, `4C4` Schiffbau, `4C8` Prämien. Bestand: `470` Laderaum, `474` Matrosen, `478`/`47C` Schiffe, `47A` mittlerer Zustand. `548` ff. Vorgabepreise der Schiffe, `5A8` ff. zuletzt benutzte Verwalterpreise (je `u16`-Paar Kauf, Verkauf).

**Verlaufsstatistik des Spiels** (`GameReader.Statistics.cs`, `Statistics.cs`, Seite „Verlauf“): Block-RVA = `OperationsRva + 0x9A0` (englisch `0x2DFC90`, deutsch `0x2DE230`, französisch `0x2FFD18`; per Codemuster bestätigt, gelesen in der englischen und der deutschen Ausgabe). Tagesroutine `0x54DE90`.
* **Listen der Städte:** `+0x0C` Tage (32), `+0x10` Wochen, `+0x14` Monate (je 25 Knoten beobachtet), `+0x18` Jahre; Knoten 12 Byte: Zahl der Städte, Zeiger auf 516 Byte je Stadt, nächstälterer Knoten. Die Woche endet an Tagen mit `(Zeit >> 8) % 7 = 6`, der Monatsknoten entsteht am 1. für den Vormonat, der Jahresknoten am 1. Januar.
* **Stadt (516 Byte):** `+0x00` Verbrauch, `+0x60` Herstellung (je Tag, alle Betriebe), `+0xC0` Bestand, `+0x120` Lieferungen durch Schiffe (Vorzeichen nicht sicher gedeutet, nicht angezeigt), `+0x180` mittlere Bestandsabnahme, je `i32[24]` Rohwerte; `+0x1E0` Einwohner `i32[4]`, `+0x1F0` Zufriedenheit `i16[3]`, `+0x1F6` zweiter Zufriedenheitswert (`Town +0x308`, Bedeutung offen), `+0x1FC` Schiffsankünfte, `+0x200` Ereignisbits wie `Town +0x2C8`. Wochen, Monate und Jahre sind Mittelwerte, Ankünfte Summen, Ereignisse verodert. Monate und Jahre sagen also nur, dass ein Ereignis vorkam; P3Tool hinterlegt sie deshalb nicht (`HistoryPoint.IsLongPeriod`) und schreibt „zeitweise“. Die Verläufe hat der Nutzer mit dem Spiel verglichen: Sie stimmen.
* **Händler** (`+0x1C`, Kette aus `0x2310` Byte, Händler 24 bis 36): `+0` ID, `+2`/`+4`/`+5` neuester Tages-, Wochen- und Monatsindex (Ringe rückwärts), `+6` Zahl der Jahre, `+8` 32 Tage, `+0xE08` 24 Wochen, `+0x1888` 24 Monate zu je `0x70` Byte, `+0x2308` Jahreskette (nächstes Jahr bei `+0x6C`), `+0x230C` nächster Händler.
* **Händlerdatensatz:** `+0` Firmenwert, `+4` Bargeld (`f32`), `+8` Löhne, `+0xC` Matrosenlohn, `+0x10` offene Kreditschulden (`f32`, Bestand), `+0x14`/`+0x18` Verkauf/Einkauf außerhalb des Markts (`f32`), `+0x1C` Grundsteuer, `+0x20` Mieteinnahmen, `+0x24` Reparaturen, `+0x28` Bau, `+0x2C` Schiffbau, `+0x30` Prämien (Einnahme), `+0x34` Entnahmen, `+0x38` Spenden, `+0x3C`/`+0x40` Warenverkauf/-einkauf, `+0x44` Lagermiete, `+0x48`/`+0x4C` Menge und Wert der Herstellung (`f32`), `+0x50` Laderaum, `+0x54`/`56`/`58`/`5A` Schiffe, Betriebe, Wohnhäuser, Kontore (`u16`), `+0x5C` Beschäftigte, `+0x60` Matrosen, `+0x64` Ansehen in der Heimatstadt, `+0x68` Ansehen aller Städte zusammen (`f32`). Einnahmen und Ausgaben sind je Zeitraum Summen, alles andere Mittelwerte.
* **Gegenprobe:** Das Bargeld des Spielers änderte sich an zwei gewöhnlichen Tagen genau um Warenverkauf minus Wareneinkauf, am Zahltag zusätzlich um Löhne, Mieten, Steuern und Prämien der Vorwoche (−487.250 gerechnet, −487.255 gelesen).

**Eigene Aufzeichnung** (`HistoryStore.cs`): Preise, Stadtkasse, eigenes Ansehen, Stadtwache, Belegung der Wohnhäuser und Wohlwollen des Fürsten führt das Spiel nicht im Verlauf. P3Tool hängt je Spieltag, an dem es Daten liest, einen Eintrag an `%LOCALAPPDATA%\P3Tool\Verlauf\verlauf-<Kennung>.bin` an (rund 2,6 KB je Tag; Kennung = Prüfsumme aus Name und Geburtstag des Spielers). Ereignisse (Belagerung usw.) kommen auch bei diesen Themen zusätzlich aus der lückenlosen Spielstatistik; Zeiträume ohne Eintrag sind als `IsMissing` gekennzeichnet und in der Grafik gestrichelt überbrückt. Für jeden Tag gilt der zuletzt geschriebene Eintrag, spätere Tage bleiben beim Laden eines älteren Spielstands erhalten. Kennung `P3V2` (seit 28.12.2026): je Stadt zusätzlich ein Byte „eigenes Kontor“ und dann 20 × `i32` Kontorbestand als Rohwert. Dateien `P3V1` ohne diese Angabe bleiben lesbar und werden beim nächsten neuen Eintrag umgeschrieben (erst neue Datei, dann Austausch; doppelte Tage entfallen dabei). Das eigene Ansehen in der **Heimatstadt** kommt aus dem Händlerdatensatz der Spielstatistik, nicht aus der Aufzeichnung.

**Stadt:** `+0x370` Lieferungen durch Schiffe, `+0x3D0` Bestand vom Vortag, `+0x430` mittlere Bestandsabnahme je Tag (14 Tage geglättet), `+0x670` Ware auf dem Weg zur Stadt (Computer-Konvois), `+0x996` Schiffsankünfte (statistischer Zähler), `+0x9BC`/`+0x9BD` Wetter heute/morgen, `+0x9B8` bis `+0x9C4` weitere Wetterwerte.

**Konvoi (`0x3C` Byte):** `+0` Händler, `+4` Laderaum, `+8` nächster Konvoi, `+0xA` erstes Schiff, `+0xC` Geschwindigkeit des langsamsten Schiffs, `+0x10` führendes Schiff, `+0x12` Status wie beim Schiff, `+0x16` Wartezeit, `+0x18` Kennzeichen, `+0x1C` Zielstadt, `+0x20` vermutlich Expeditionskasse, `+0x24` bis `+0x38` Expeditionsdaten.

**Schiffsweg:** `Ship +0x24` Zeiger auf den Weg, `+0x28`/`+0x2C` Schritt je Einheit, `+0x34` Wegpunkt. **Unwetter:** Schiffstabelle `+0x20`, 16 × 12 Byte: Schiffsdatensatz, Restdauer, x, y, Art (0 und 2 schaden, 1 ist Flaute; 2 kam nur im Winter vor, also vermutlich Eisberg).

**Heirat** (Spielcode englisch; Porträttabelle `0x6726BC` in allen drei Programmständen gleich; am Spieler von Partie 1 geprüft: Porträt 0, Bonus 1). Rechnung in `MarriageRules`, Tabelle in `MarriageCandidates`. Der Ablauf eines Angebots ist aus dem Code abgeleitet und noch nicht im Spiel beobachtet.
- Ehepartner bringen festes Ansehen in der Heimatstadt (`0x4F81A3`), gekoppelt an das Porträt. Frauen: Bonus 0 = 5, 11, 13, 8, 9; 1 = 6, 7, 14, 0, 4; 2 = 10, 12, 1, 2, 3. Männer: 0 = 26, 28, 17, 22, 22; 1 = 25, 27, 16, 23, 23; 2 = 15, 18, 20, 21, 21. Spieltexte: unbekannt, bekannt, beliebt, äußerst beliebt (3, nur Computer-Händler).
- Bilder: `images\Gesichter\Frauen_nett|normal|ernst\Frau_1..5.bmp` = 0–14, `Mann_nett|normal|ernst\Mann_1..5.bmp` = 15–29; 104 × 132, Magenta ist durchsichtig.
- Vermittler (Termin `16`, `0x4E8234`) prüft etwa alle 90 Tage: min(Firmenwert/10.000, 30) + min(Gesamtansehen `0x4F73D0`, 30), mindestens 20; Kampfruf ab 20 schließt aus, 10–19 wird abgezogen, darunter +10. Brief, wenn die Summe von vier Zufallswerten 0–15 die Punkte nicht übersteigt.
- 1. Brief (`21`): 3.000–8.000 Goldstücke, 14 Tage. Nach Annahme Termin `17` (2–8 Tage) mit den Zufallswerten: Wert `+4` % 3 = Bonus, (Wert / 3) % 5 = Platz in der Gruppe. 2. Brief (`22`) mit Porträt, 14 Tage. Hochzeit (Termin `15`) 14–21 Tage nach der Zusage.
- Mitgift (`0x4E7C74`): Punkte = je eigenes Schiff Laderaum-Rohwert / 40.000 (abgerundet), minus Bonus. Bis 5 Schnigge, 6 Kraier, 7 und 9 Kogge, 8 Kraier + Schnigge, 10 Kogge + Schnigge, darüber Kogge + Kraier. Zustand (23 + 3 × (Bonus − Zufall 0–3)) / 32.

**Terminarten** (Verteiler `0x4D85C0`, Tabelle `0x4D8A28`). Namen in Großbuchstaben stehen so im Programm, die Zuordnung zu den Nummern ist aus Handler und Daten erschlossen: `01` Kredit, `02` Bürgermeisterwahl, `07` Stadtfest, `0A`/`36` Versteigerung, `0C` Landtransport, `0D` Wetter, `0F` Einbruch, `00` Gewürzlieferung, `11` Lieferauftrag, `12` Expedition, `15` Hochzeit, `16` Heiratsvermittler, `17` Heiratsangebot, `18` Firmenanteil, `1B` Auftrag, `1C` Seuche, `1D` Feuer, `20` Eldermannwahl, `23`/`24`/`34` Boykott und Blockade, `28` Kapitän, `2E` Ratssitzung, `30` Sondersteuer der Hanse, `32` Eldermann-Aufgabe, `35` Hafen wieder eisfrei.

**Offen:** siehe Abschnitt 3.O.

### N. Pechverbrauch einer Belagerung (27.12.2026)
Quelle: Spielcode der englischen Ausgabe, mit den Garnisonen aller 25 Städte von Partie 1 durchgerechnet. Der Kampf ohne Pechnase ist an zwei echten Belagerungen bestätigt. Der Verbrauch mit Pechnase ist am 31.01.1308 in Lübeck gemessen (Partie 1, siehe unten).

* **Ablauf:** Kampfobjekt je Stadt, Schritt `0x6281F0`–`0x629C28` (256 Schritte je Tag), Auslöser `0x634BA0`.
* **Verbrauch** (`0x629078`–`0x629112`): Pech kommt direkt aus dem Marktbestand der Stadt (`Town +0x40`). Je Schritt, solange das Tor hält: 400/256 Rohwert, wenn am angegriffenen Tor eine Pechnase steht, dazu 40/256 je Schütze (höchstens so viele wie angreifende Fußsoldaten). Schützen gießen also auch ohne Pechnase. 200 Rohwert = 1 Fass. Ohne Mauer kein Verbrauch.
* **Wirkung:** Ein Schütze mit Pech macht 68 statt 24/32/36 Schaden an Fußsoldaten.
* **Tor:** 65.536 Punkte, die Ramme nimmt 23 je Schritt → Bruch nach etwa 11 Tagen; eine Pechnase allein verbraucht bis dahin höchstens 22 Fass.
* **Heer:** `N = Einwohner × (765 × (Schwierigkeit + 2) + 2 × Zufall 0..255) / 2550`; Fußsoldaten, Bogen, Armbrust, Musketen, Geschütze = `N` × (262/131/99/0/55, ab 1350 auch 262/131/0/87/55, ab 1400 auch 262/0/99/87/55) / 65536, höchstens 40/22/18/15/6.
* **Ende:** Die Angreifer ziehen ab, wenn ihre dreifache Stärke unter der der Verteidiger liegt oder keine Fußsoldaten mehr leben. Die Stadt fällt bei offenem Tor und doppelter Übermacht oder ohne Wachen.
* **Messung mit Pechnase (Lübeck, 31.01.1308):** Nach 188 Schritten hatte das Tor genau 188 × 23 und die Ramme genau 188 × 27 Punkte verloren. Über 289 mitgeschriebene Schritte stimmen Truppen, Tor, Ramme, Torgeschütz und `+0x62C` auf den Rohwert genau mit `SiegeForecast` überein. In den einzeln mitgeschriebenen Schritten kostete jeder 3 Rohwerte Pech und veränderte den Rest `+0x62C` um −8, wie berechnet (400 + 9 Schützen × 40 = 760). Der weitere Verlauf und der Gesamtverbrauch sind noch offen.
* **Schützen an der Pechnase** (`0x629142`–`0x62920F`): je Truppenart `(Rest / 2 + Anzahl × Kessel) / Rest`, wobei `Rest` nach jeder Art um deren Anzahl sinkt. Truppen und Geschütze zählen abgerundet; der Nachkommateil ist der Zustand des vordersten.
* **Ausfall** (`0x634820`): setzt nur `+0x78` (Tor offen), danach läuft derselbe Kampf weiter; möglich ab Kampfbeginn. Die Zahl der Verteidiger kommt in jedem Schritt aus der Garnison (`Town +0x998`), neue Wachen kämpfen also sofort mit. Die Belagerung endet mit dem Sieg sofort (Bit `0x10` in `Town +0x2C8`), nach dem Fall folgen `+0x3C` Schritte Plünderung.
* **Beginn der Belagerung** (`0x6349F0`, Aufruf `0x530FCC`): Das Spiel rechnet Stadt und Wohlwollen einmal täglich bei Einheit `8 × Listenplatz + 7` (von 256) ab. Ist das Wohlwollen dann nicht größer als die Tagesabnahme, beginnt die Belagerung sofort; weniger als 28 Tage nach der letzten bleibt es stattdessen auf 1. In Memel (Listenplatz 24) ist das gegen 18:40 Uhr. Bestätigt: Belagerung am Abend des 29.04.1308; P3Tool hatte wegen der vorher nicht berücksichtigten Uhrzeit den 30.04. genannt. Mitgeschrieben: Das Wohlwollen in Lübeck (Platz 9) sank am 30.04.1308 genau bei Einheit 79.
* **Nachrüsten** (vom Nutzer als hilfreich bestätigt; `0x51D4C0`, wöchentliche Ausbildung `0x510C94`): je Mann 20 Bettler (`Town +0x2E4`), 50 Rohwert (5 Stück) der passenden Waffe – beim Spieler als Bürgermeister aus seinem Kontor, sonst vom Markt –, ein genehmigter Platz (`+0x9A0`) und je Art höchstens 10/20/40 Mann nach Mauerstufe. An jedem siebten Tag (`Tag mod 7 = 0`) wechselt je Art ein Mann aus der Ausbildung in den Dienst. Der Befehl prüft keine Belagerung; ob das Spielfenster ihn dann anbietet, ist nicht erprobt. Den Zuzug der Bettler (`0x51C0E0`) überspringt der Tagesablauf während einer Belagerung (`0x51BCD6`), `+0x9A4` bleibt dabei auf dem alten Stand (Lübeck 01.02.1308: 1 Bettler, gespeichert 24 je Tag). Fällt ein Verteidiger (`0x51D5F0`), kommen 15 Bettler dazu, die Stadt verliert 5 Einwohner und sein Platz wird frei; an der Mitschrift bestätigt (1 → 16 Bettler, 7.561 → 7.556 Einwohner).
* **Torgeschütze:** `+0x250` zeigt auf Einträge zu 12 Byte (Gebäudeplatz bei `+8`), beschossen wird Eintrag `+0x6C`. Bombarde: 432 Kampfstärke, Katapulte nehmen ihr 12 je Schritt; Kanone: 1.080 und 5. Belagerungstürme gibt es im Spiel nicht.
* **Vorhersage** (`SiegeForecast`): Vom 03.02. bis nach dem Torbruch (1.733 Schritte) stimmen Truppen, Tor, Ramme, Geschütz und Pechrest exakt; das Pech im Kampf betrug dabei rund 15 Fass wie vorhergesagt. Der Kampf nach dem Torbruch ist an Lübeck über 705 Schritte (10. bis 13.02.1308) exakt bestätigt; Ende und übrige Stadtwachen (9) waren seit dem 03.02. richtig vorhergesagt. Ausfall am 03.02. (Spielstand neu geladen): Sieg nach 989 Schritten am 07.02. mit 7 Stadtwachen, auf den Schritt genau wie berechnet; Tor und Ramme bleiben dabei unverändert, Pech wird im Kampf nicht mehr verbraucht.
* **Freikauf am Stadttor** (Fenster `0x5F31C0`, Annahme `0x5F33A9`–`0x5F3470`, Buchung `0x634660`): Mindestbetrag = `10 × E + (Anmarsch × (Listenplatz + 1)) mod (5 × E)`, `E` = Einwohner (höchstens 10.000), Anmarsch = Belagerung `+0x66` (`0x900`–`0x1300`). Kein Zufall, unabhängig vom Füllstand der Stadtkasse; bezahlt wird aus ihr. Verhandlung `Fürst +0x101A`: 2 = noch kein Angebot; ein abgelehntes Angebot ab der Hälfte setzt sie auf 1, jedes andere abgelehnte auf 0 (beendet). Nicht möglich während des Abzugs und nach dem Fall. Die Pfeile ändern das Gebot um 1.000. Im Spiel bestätigt (Lübeck 03.02.1308, Mindestbetrag 97.710, je Gebot neu geladen): 48.854 → „You are just as mean as all the other skinflints …“, Stand 0; 48.855 und 97.709 → „You don't appear to care very much for the town's welfare. Perhaps you'd like to try again.“, Stand 1; 97.710 → „Well what have we here! …“, Belagerung sofort beendet, Stadtkasse genau um 97.710 kleiner. Der Betrag lässt sich eintippen.
* **Ergebnis:** heutige Garnisonen im Mittel 12–18 Fass, höchstens 28 Fass (Köln). Über 1.944 Kombinationen größerer Garnisonen und Heere höchstens 39,3 Fass → Vorgabewert **40 Fass**.
* **Gegenprobe an der Verlaufsstatistik:** Brügge (belagert 27.11. bis 14.12.1307) verbrauchte im Kampf 3,9 Fass in fünf Tagen, Hamburg (2. bis 17.12.1307) 3,8 Fass in sieben Tagen, beide ohne Beteiligung einer Pechnase; der Nachbau ergibt dafür 1 bis 4 Fass in 5 bis 15 Tagen.
* **Normaler Verbrauch:** Während der Belagerung verdoppelt sich der Tagesverbrauch der Stadt (Brügge 0,45 → 0,89, Hamburg 0,47 → 0,95 Fass). In den 10 bis 14 Tagen vor dem Kampf gehen so weitere 9 bis 13 Fass weg. Mit den heutigen Garnisonen (im Kampf höchstens 28 Fass) reichen 40 Fass auch dafür.

### O. Feldkatalog aller Datensätze (Nachtrag 27.12.2026)
`src/Diagnostic/GameFields.txt` beschreibt **jedes Byte** der Datensätze im Spielspeicher und ist die maßgebliche Quelle für Offsets; die Tabellen oben erklären die Zusammenhänge. Je Angabe steht der Stand dabei: `g` am Spiel oder an Aufnahmen geprüft, `c` aus dem Spielcode, `v` vermutet, `o` offen, `-` ungenutzt. Die Tests prüfen, dass kein Byte fehlt oder doppelt beschrieben ist. Der Datenbrowser und `--raw-probe` zeigen die Datensätze danach an. **Mit der Spielanzeige ist der Katalog nicht abgeglichen.**

**Gemessen:** `ReadRawData` kostet rund 25 ms je Aktualisierung (ohne: rund 55 ms). `GamePollingService.ReadsRawData` ist deshalb nur bei offenem Datenbrowser eingeschaltet.

**Tägliche Importe** (`Town +0x9B4` = erster Eintrag, je 20 Byte): `+0` nächster, `+4` heutige Menge (Rohwert, geht auf den Markt), `+8` Tagesverbrauch der Hanse, `+0xC` höchster und `+0xE` heutiger Anteil daran (von 1024), `+0x10` Betriebsart (Ware über Tabelle `0x672C2C`), `+0x11` Stadt. Täglich in `0x50FE40`: Mit `a`, `b`, `c` = ersten drei Preisschwellen fällt der zulässige Anteil von 1024 beim Marktbestand `a + 0,6·(b − a)` auf 0 bei `c`. Liegt er über dem heutigen Anteil, steigt dieser um 10 bis zum Höchstwert; sonst gilt sofort der zulässige Anteil (mindestens 4), und der gespeicherte sinkt um 2. Der Import bremst also erst kurz vor `c`. Höchster Anteil (`0x5462F0`): 1024 / (Städte × 3/16, ganzzahlig) mal Wein 500, Salz 700, Felle 200, sonst 100 von 1024; bei 24 oder 25 Städten also 125, 175 und 50. Welche Stadt importiert, legen Merkmale der Karte beim Spielstart fest (`0x5458D0`: Bit `0x40000` Felle, `0x80000` Wein, `0x100000` Salz). Weitere Importe kann Vorgang `0xAE` anlegen (`0x50FE00`); was ihn auslöst, ist nicht gefunden. Partie 1: Wein in London, Brügge, Lübeck; Salz in Groningen, Hamburg, Lübeck; Felle in Bergen, Oslo, Malmö. Die Mengen zählen in der Warenbilanz als Herstellung, in der Verlaufsstatistik des Spiels nicht (`+0x60` bleibt 0). Während einer Belagerung (`Town +0x2C8`, Bit `0x10`) entfällt der Import (`0x51BC9B`). **Gegenprobe Wein in Lübeck (03. bis 09.04.1308):** Import 11,7 Fass je Tag minus Verbrauch (11,6 fallend auf 11,4) ergibt an jedem Tag ohne Lieferung die Bestandsänderung der Spielstatistik auf 0,1 bis 0,2 Fass genau. Im Spiel ist der Import dort kaum zu sehen, weil der Verbrauch ihn aufwiegt. Der Nutzer hat daraufhin alle täglichen Importe als geprüft freigegeben; einzeln gemessen ist nur Wein in Lübeck.

**Gewürzlieferungen** (Terminart `00`, `0x4DB330`): `+0` Grundtermin, `+4` Menge (200 = 1 Fass), `+8` Stadt. Alle 10 bis knapp 14 Tage; Menge = 40 Tagesverbräuche der Hanse weniger die Bestände aller Märkte, mindestens 0. Ziel zufällig unter den vier Städten, die dem Kartenpunkt (0, 1500) am nächsten liegen. Menge und Ziel stehen schon im Termin. Nur wenn `0x6DF31C` = 0. Am 10.01.1308 stand in Partie 1: 15.314 (76,6 Fass) für Brügge am 11.01.; die Ankunft ist nicht mit der Spielanzeige abgeglichen.

**Dateien des Spiels:** Neben Spielständen (`Save\Ein|Kam|Mehr\*.pat`) kennt die englische exe nur Autorouten (`Save\AutoRoute\*.rou`). Für die Einstellungen der Kontorverwalter gibt es kein Dateiformat zum Laden.

**Schiffsnamen:** `Ship +0x15E` ist eine Namensnummer. Unterhalb der Zahl bei `SHIPS_TABLE +0x3D8` (300) stammt der Name aus der Liste des Spiels, darüber aus den vom Spieler vergebenen (Zeiger auf Texte `+0x3B4`/`+0x3B8`, auf Anfänge `+0x3C8`/`+0x3CC`). Dieselben Nummern stehen in Briefen und Terminen; Bit 15 = Konvoi.

**Einzelne neue Angaben:** `GameWorld +0x0C` Beginn der Partie. Händler `+0x04` Badehaus, `+0x14` Entdeckerruhm und `+0x16` Kampfruf (8.8), `+0x1B` Zwielichtigkeit, `+0x22` Zuverlässigkeit, `+0x608` verbotene Städte. Schiff `+0x3A` verfolgtes Schiff, `+0x124` Gewinn der Route. Stadt `+0x2C3` Hungerzähler (über 80 beginnt die Hungersnot, unter 10 endet sie), `+0x308` Versorgung, `+0x6D0` bevorzugte Handwaffe, `+0x6DC` bestochene Ratsherren, `+0x775` Stillstand des Waffenschmieds, `+0x990` Wochenzahlung für den Auslieger, `+0x9A4` Bettler der letzten 8 Tage. Belagerung `+0` Tor und `+4` Ramme (65536 = 100 %), `+0x78` Tor offen, `+0x79` gefallen, `+0x57C`/`+0x580` Kampfstärke, `+0x584` Tag.

**Freie Plätze:** Gebäude hängen in einer Kette ab `Town +0x760`, Routenhalte ab dem Tabellenkopf `+0`. Belegte Betriebe erreicht man über das Kontor (`+0x2CC`, nächster `+8`), Briefe über den Händler (`+0x0A`, nächster `+6`).

**Termine und Briefe:** Der Inhalt hängt von der Art ab (`[termin.XX]`, `[brief.XX]` im Katalog). Verteiler: Termine `0x4D85C0`, Briefe `0x47F5DF` (Tabelle `0x48664C`), Chronik `0x47F2C8`, Vorgänge `0x535776`/`0x537030`. Die Wochenabrechnung besteht aus drei Briefen desselben Tages: `11` Steuern, `10` Mieten, `0F` Löhne. Briefarten ohne eigenen Text sind Folgeeinträge.

**Briefkategorien** wie im Spiel (Tabelle `0x6C0198`): öffentlich, amtlich, persönlich, Handelsinfos. Der Brief „Autohandel“ erscheint je beendetem Umlauf einer Route mit Einnahmen und Ausgaben; daraus entsteht der Reiter „Gewinn und Verlust“.

**Computer-Händler (Termin `04`):** alle ein bis zwei Tage je Händler. Jede 4. Prüfung setzt Vorratsziele (Verbrauch × 14/28/35 Tage), jede 31. verteilt die Schiffe; dazu Wohnhäuser, Kredit bei Bargeld unter 5.000 und Gildenbeitritt. Neue Kontore, Schiffe und Betriebe sind eigene Termine.

**Aufträge (Termin `1B`):** kleine Drehbücher (`missions_addon`); „Schritt“ ist die nächste Anweisung. Die meisten sind Geschichtsereignisse, der Rest Kneipen- und Briefaufträge.

**Kapitäne** nehmen ab etwa 51½ Jahren zufällig ihren Abschied und verlassen das Schiff im Hafen.

**Landesfürst:** Jede Stadt hat einen. Der früher „Ausbaustufe des Heeres“ genannte Wert ist der Stand der Freikauf-Verhandlung am Stadttor. Heer: `N = Einwohner × (765 × (Schwierigkeit + 2) + 2 × Zufall 0..255) / 2550`; Fußsoldaten, Bogen, Armbrust, Musketen, Geschütze = `N × 262/131/99/0/55 / 65536` (ab 1350 und 1400 andere Anteile), höchstens 40/22/18/15/6. Die 1.020 „Truppenplätze“ einer Belagerung sind nur Zeiger auf gezeichnete Soldaten.

**Anklagen (Termin `05`, Vorgang `0x81`):** Arten 0–15 siehe `Charge` in `WorldData.cs`. Unzucht, Ketzerei und „Erde ist rund“ (5–7) lost das Spiel im Tagesabschluss aus (`0x4DCD90`): reihum ein Händler, nur ab Firmenwert 100.000, Wahrscheinlichkeit `(Händlerzahl × 205 / 36 + 1) / 1024`. Urteil (`0x4E5B84`): ab zwei bestochenen Ratsherren (`Town +0x6DC`, 4 × `u8`) Freispruch, bei einem 61 %, sonst Verurteilung. Strafe der Arten 5–7: 0,2 bis 0,8 % des Firmenwerts, kein Verlust an Ansehen.

**Baden und Beten** verändern keinen Wert: `Händler +0x04` (letztes Bad) bestimmt nur die Begrüßung im Badhaus, der Knopf zum Beten schickt keinen Vorgang. Die Tippsammlung empfiehlt beides alle drei Wochen gegen Anklagen; der Spielcode stützt das nicht. Deshalb gibt es dafür keinen Hinweis, sondern „Anklage“.

**Spielstanddatei** (Schreiben `0x549CC0`, Laden `0x549F40`): Kennung (`0xAFFE`, Version `0x85`), `0x4C` Byte Einstellungen, 3 × `u32`, dann mit der Marke `0xAFFE` getrennt: GameWorld (`0x52F870`; Städte, Entfernungen, Landesfürsten, Betriebe, Kontore, Händler, Ereignisse, Übersee), Schiffstabelle (`0x504010`; Schiffe, Konvois, Personen), Briefe (`0x4D62B0`), Routen (`0x4D4B60`), Termine (`0x4D80F0`), Seekämpfe (`0x6E55D0`), Namenslisten (`0x511C60`).

**Nicht im Katalog:** laufende Seekämpfe, die Fernhandelskette (`GameWorld +0xE4`) und die Zusatzdaten der Computer-Händler (`Merchant +0xEC`); in allen Aufnahmen leer. **Noch offen** sind einzelne Bytes, vor allem in seltenen Brief- und Terminarten; Liste: im Katalog nach `;o;` suchen. Dazu Einzelbits in `Ship +0x3C` und Konvoi `+0x18` sowie die genaue Bedeutung der Vorgangsarten (Mehrspieler-Befehle).

---

## 4. Waren-Definitionen & Skalierungsfaktoren

Im Spielspeicher liegen alle Warenmengen als Ganzzahlen vor. Um sie in Einheiten des Spiels umzurechnen, muss durch den warenabhängigen Faktor dividiert werden:

| WareId | Name (DE) | Name (EN) | Einheit | Skalierungsfaktor | Umrechnung |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **0** | Getreide | Grain | Last | **2000** | `raw / 2000` |
| **1** | Fleisch | Meat | Last | **2000** | `raw / 2000` |
| **2** | Fisch | Fish | Last | **2000** | `raw / 2000` |
| **3** | Bier | Beer | Fass | **200** | `raw / 200` |
| **4** | Salz | Salt | Fass | **200** | `raw / 200` |
| **5** | Honig | Honey | Fass | **200** | `raw / 200` |
| **6** | Gewürze | Spices | Fass | **200** | `raw / 200` |
| **7** | Wein | Wine | Fass | **200** | `raw / 200` |
| **8** | Tuch | Cloth | Fass | **200** | `raw / 200` |
| **9** | Felle | Skins | Fass | **200** | `raw / 200` |
| **10** | Walöl (Tran) | WhaleOil | Fass | **200** | `raw / 200` |
| **11** | Holz | Timber | Last | **2000** | `raw / 2000` |
| **12** | Eisenwaren | IronGoods | Fass | **200** | `raw / 200` |
| **13** | Leder | Leather | Fass | **200** | `raw / 200` |
| **14** | Wolle | Wool | Last | **2000** | `raw / 2000` |
| **15** | Pech | Pitch | Fass | **200** | `raw / 200` |
| **16** | Eisenerz | PigIron | Last | **2000** | `raw / 2000` |
| **17** | Hanf | Hemp | Last | **2000** | `raw / 2000` |
| **18** | Keramik | Pottery | Fass | **200** | `raw / 200` |
| **19** | Ziegel | Bricks | Last | **2000** | `raw / 2000` |
| **20** | Schwerter | Sword | Stück | **10** | `raw / 10` |
| **21** | Bogen | Bow | Stück | **10** | `raw / 10` |
| **22** | Armbrust | Crossbow | Stück | **10** | `raw / 10` |
| **23** | Muskete | Carbine | Stück | **10** | `raw / 10` |

*Spielregel:* 1 Last entspricht 10 Fässern.

---

## 5. Berechnungsmodelle des Konvoiplaners

### A. Bürgerverbrauch pro Woche
$$\text{Bürgerverbrauch} = \left( \frac{\text{Arme}}{1000} \cdot B_{\text{Arm}} + \frac{\text{Wohlhabende}}{1000} \cdot B_{\text{Wohlh}} + \frac{\text{Reiche}}{1000} \cdot B_{\text{Reich}} \right) \cdot \text{SaisonFaktor}$$
* Datenbasis: `CitizenConsumption.csv` (Verbrauchswerte in Fass/Woche je 1000 Bürger).
* Lastwaren werden durch 10 geteilt.
* Bettler haben keinen Verbrauchswert.
* **Winterzuschlag:** Für Holz und Felle gilt in den Monaten Dezember, Januar und Februar: `SaisonFaktor = 1.2` (sonst `1.0`).

### B. Betriebsverbrauch pro Woche (Spielerbetriebe)
$$\text{Betriebsverbrauch} = \text{Basisverbrauch} \cdot \text{Betriebsanzahl} \cdot \text{AnzahlFaktor} \cdot \text{EffizienzFaktor} \cdot \text{WinterFaktor}$$
* **Basisverbrauch:** Aus `BusinessConsumption.csv`.
* **Betriebsanzahl:** Ermittelt über die verkettete Betriebskette des Spieler-Kontors (`+0x2CC`).
* **AnzahlFaktor:** Aus `BusinessCountFactor.csv` nach Betriebsanzahl (Stufen: 1–2 $\rightarrow$ 1; 3–5 $\rightarrow$ 3; 6–8 $\rightarrow$ 6; $\ge$9 $\rightarrow$ 9).
* **EffizienzFaktor:** Aus `InefficiencyFactor.csv` (anhand Facility-Produktivität bei `Town +0x840`).
* **WinterFaktor:** Aus `WinterProductionFactor.csv` (nur in Wintermonaten Dez–Feb).

### C. Fahrzeit und Umlaufdauer (`SeaTravel.cs`)
Rechnung des Spiels (`0x5169C0`):
* **Strecke:** Summe über alle Wegstücke `16 × längere + 7 × kürzere Achse`. Seewege: Zeiger bei RVA englisch `0x2CBDC8`, deutsch `0x2CB408`, französisch `0x2CBDE8` → Objekt `+0x10` → Städte × Städte Zeiger → Punkte und Anzahl.
* **Geschwindigkeit:** `e = (4096 − 614 × Ladung) × Typwert >> 12` mit Schnigge 635, Kraier 693, Kogge 520, Holk 578 (Ladung 0 bis 1); Zustand `c = 130 × Zustand / Höchstwert + 165`, begrenzt auf 204 bis 256; `v = e × c >> 10`. Ein Konvoi fährt so schnell wie sein langsamstes Schiff. Der Kapitän hat keinen Einfluss.
* **Dauer:** `Strecke × 8 / v` Zeiteinheiten (256 = 1 Tag). 135 von 173 gemessenen Fahrten stimmen auf höchstens 3 Einheiten.
* **Hafenzeit:** Einlaufen, Auslaufen und jeder Halt je 0,25 Tage; dazu die Wartung (`Ship +0x3E`, Abschnitt 3.J).
* **Flussstädte** (Bit `0x01` in `Town +0x2C8`: Köln, Thorn, Nowgorod) sind für Kogge und Holk gesperrt (`0x5168B0`).

### D. Versorgungsmenge und Vollversorgung (`SupplyPlanner.cs`, `PurchasePlanner.cs`)
* **Lademenge** = Fehlmenge der Stadt je Tag × Umlaufdauer. Was eine Stadt über den eigenen Bedarf hinaus herstellt, kommt als Rückfracht ins Lager zurück, soweit es andere brauchen. Vom Nutzer im Spiel bestätigt (27.12.2026): Die Route lädt die angegebene Menge aus dem Kontor.
* **Beladung und Konvoi** (`RoutePlanner.cs`): Mit zugeordnetem Konvoi zählen sein Laderaum und sein langsamstes Schiff. Die Auslastung (Hin- und Rückfahrt getrennt) beginnt bei 0 % und wird so lange neu berechnet, bis sie zur Ladung passt, höchstens 100 %. Ohne Konvoi gilt die eingegebene Auslastung (Vorgabe 75 %); „mindestens … Fass“ ist die größere Ladung geteilt durch diesen Wert. Von selbst erkannt wird ein Schiff oder Konvoi des Spielers, dessen laufende Route genau Lager und Stadt anfährt.
* **Reserve:** verlängert die Lieferung um ganze Tage (Reparatur, Eis, Belagerung, Hafenangriff), ändert aber die Umlaufdauer nicht.
* **Mauerbau:** Baustoffe einer laufenden Mauer zählen beim Überschuss immer als eigener Bedarf der Stadt. Der Schalter „Baustoffe für den Mauerbau mitliefern“ entscheidet nur, ob ein Fehlbetrag dafür geliefert wird.
* **Einkauf durch den Verwalter:** Rückfracht = eigener + gekaufter Anteil. Gekauft wird, was die eigenen Betriebe je Umlauf (nach ihrem Rohstoffbedarf) nicht hergeben. Lagerbestand = Rückfracht × Vorrat in Umläufen (Vorgabe 2) + eine Woche Rohstoffbedarf der eigenen Betriebe; im Lager selbst zählen statt der Rückfracht die Lieferungen aller Routen der Region und der Routen zu anderen Lagern je Umlauf.
* **Einkaufsrabatt:** Kontorverwalter (`0x4FF7E8`) und Kapitäne auf Autoroute (`0x4D5347`) bekommen denselben Rabatt: 2 % je volle 43 Handelspunkte, höchstens 10 % ab 215 Punkten. Beim Verkaufen gibt es keinen. Die Preisgrenze des Kapitäns gilt annähernd für den Preis nach Rabatt (Faktor `2560 ÷ (2560 − Handelspunkte)` in `0x52EC50`), die des Verwalters für den Marktpreis davor. **Arbitrage:** Im mittleren Preisbereich liegen Kauf- und Verkaufspreis näher beieinander als der Rabatt; dort bringt Kaufen und sofortiges Verkaufen je Einheit `Verkaufspreis − Kaufpreis × (1 − Rabatt)`. Gerechnet am 18.01.1308 mit 10 %: Lübeck Eisenwaren höchstens rund 12.000 je Durchgang (Marktbestand 147 bis 971), im Mittel aller Städte 3.000; Felle 2.600, Tuch 1.300, Wein 1.200. Mit 6 % nur gut ein Drittel davon. Im Spiel noch nicht erprobt.
* **Importe in der Planung:** Tägliche Importe zählen wie Herstellung, und zwar mit der Höchstmenge (`GoodFlow.Create(…, withFullImports: true)`), weil der laufende Kauf des Verwalters die Drosselung verhindert. Die Warenbilanz zeigt weiter die heutige Menge. **Gewürze:** In jeder der vier möglichen Zielstädte kauft der Verwalter bis zu zwei Wochenbedarfe der Hanse (längster Abstand zweier Lieferungen: 14 Tage; `PurchasePlanner.GetSpiceLimit`), der Stadt bleiben rund sieben Wochenbedarfe (im Mittel vier Lieferungen, bis sie wieder an der Reihe ist). Jede Route dieser Städte lädt bis zu dieser Menge. Für Deckung und Ausgleich der Regionen bringt jede der vier im Mittel ein Viertel des Hansebedarfs (`SupplyPlanner.AddSpices`).
* **Verkauf durch den Verwalter:** Er verkauft täglich, solange der Marktpreis über der Grenze liegt und mehr als die eingestellte Menge im Kontor ist (`0x4FF780`; Preis → Bestand `0x52EA80` mit Preis − 0,9). Empfehlung = Verkaufspreis bei zwei Wochenbedarfen der Stadt samt Mauerbau, mindestens Grundpreis × 100 % (einstellbar). Bleibt ein eigener Überschuss, den niemand braucht, gilt nur die Untergrenze. Je Ware gibt es im Spiel nur eine Anweisung, Kauf oder Verkauf.
* **Höchstpreis:** Der Verwalter kauft, bis der Marktpreis seine Grenze erreicht (`0x4FF780`; Preis → Bestand `0x52EC50` mit Preis + 0,9). Die Grenze legt damit fest, wie viel der Stadt bleibt. Empfehlung = kleinerer Wert aus Grundpreis × 125 % (einstellbar) und dem Kaufpreis bei zwei Wochenbedarfen der Stadt samt Mauerbau. Ist die Rücklage für Konvois gesperrt (`Office+0x3B4`), kann die Route sie nicht laden.
* **Vollversorgung:** Je Gebiet (Lager mit zugeordneten Städten) werden Verbrauch und Herstellung aller Städte verrechnet; Fehlmengen gleichen andere Gebiete aus. Je Stadt stehen Herstellung und Anteil am Bedarf des Gebiets dabei.
* **Mauerbau in der Planung:** Er zählt mit vollem Tempo (12 Teile je Woche und Stadt) zum heutigen Bedarf. Für neue Betriebe wird der offene Rest auf 52 Wochen verteilt; mit der Bedarfsspitze wären es im Spielstand vom 10.01.1308 747 statt 391 Betriebe gewesen.
* **Neue Betriebe** hängen vom Ziel ab, das der Nutzer zuerst wählt:
  1. *Nichts mehr vom Markt kaufen:* heutige Einwohner; fremde Herstellung zählt nur in ihrer eigenen Stadt, den Rest müssen eigene Betriebe liefern.
  2. *Voll ausgebaute Städte versorgen:* Bürgerverbrauch je Stadt auf die Einwohnerzahl der Bauweise hochgerechnet, Anteile der Gruppen wie heute.
  3. *Möglichst viele Einwohner:* nur Arme (`CitizenConsumption.csv`); danach Betriebe für Waren der Reichen und Wohlhabenden, bis alle Einwohner Arbeit haben.
* Rohstoffe der neuen Betriebe sind eingerechnet. Sie kommen in Städte, die die Ware effizient herstellen, und dort bevorzugt dahin, wo es insgesamt die wenigsten Arbeitsplätze gibt. Die heutige Einwohnerzahl zählt nicht (Vorgabe des Nutzers).
* Bei Ziel 2 und 3 begrenzt die Stadtgröße die Arbeitsplätze: ein Arbeiter je vier Einwohner (Tippsammlung). In der laufenden Partie sind es etwa fünf, vermutlich weil Bettler, Wache und Handwerker keinen Betrieb haben.
* Obergrenzen je Stadt: 237 Weingüter, 211 Hanfhöfe; darüber stellt das Spiel laut Patrizierforum nichts mehr her (nicht selbst geprüft). Größe voller Städte laut Forum: 43.000–55.000 (Sechserblöcke), 55.000–70.000 (lückenlos), ohne Fischer 6.000–8.000 weniger.
* **Bauweise** (`TownSize.cs`): organisch = einstellbarer Durchschnittswert für alle Städte (Vorgabe 45.000); lückenlos = Baufläche × 4,66 + 110 je Fischerplatz (nur wo Fisch oder Tran möglich ist); Sechserblöcke = 77 % davon. Geeicht an Köln (67.500 ohne Fischer), gegengeprüft an Stockholm, Riga und Ø 63.700 je Stadt aus dem Patrizierforum. Schätzung, einige Tausend Abweichung möglich.
* **Baufläche** (`BuildingLand.cs`): Stadtkarte `Town +0x80C`, 128 × 226 Felder zu 1 Byte, Index `x × 226 + y`. Werte: `0x10` Umland, `0x11` Mauerrand, 3/4 Landstraße, 5/7–10 Mauer und Tore, 6 Kartenrand, `0x0C`–`0x0E` Wasser, `0x1E` freier Fischerplatz (fünf Felder je Haus), `0x20`–`0x3F` freies Land außerhalb und ab `0xA0` innerhalb der Mauer, `0x0B`/`0x8B` Gebäude, `0x80` Hafen; Bit `0x80` = innerhalb der Mauer. Fischerplätze samt gebauter Häuser treffen die Forumsliste (Lübeck 88, Aalborg 53, Oslo 62).
* **Ausbaureihenfolge** (`SupplyPlanner.Order.cs`): Alle Neubauten, geordnet nach der Ware mit dem größten Mangel in der Hanse; Rohstoffbetriebe zuerst.
* **Ausgleich der Regionen:** Je Lagerpaar eine Route hin und zurück mit eigenen Werten für Auslastung, Schiff und Export (`HubRoute.cs`, gespeichert in `app-settings.json`). Sie hängt nicht mehr am Schalter „Route exportieren“ der Lagerstädte; deshalb fehlten früher die Dateien.
* **Zuzug** ist bei Ziel 1 nicht eingerechnet: Neue Einwohner verbrauchen mehr, als ihr Betrieb liefert; eine Rechnung damit wächst ohne Ende.
* Im Live-Modus wird die Planung höchstens alle fünf Sekunden neu gerechnet.
* Anzahlfaktor der Betriebe 1,03 / 1,06 / 1,10 ab 3 / 6 / 9; der Bürgerverbrauch im Speicher entspricht `CitizenConsumption.csv`. Fischer in Tran-Städten liefern je Betrieb 1500 Fisch und 810 Tran (Rohwert je Tag), sonst 2000 Fisch.

---

## 6. Dateiformate & Exporte

### A. Handelsrouten-Dateien (`.rou`)
Das Spiel speichert Handelsrouten unter `Save\AutoRoute` mit der Endung `.rou`.
* **Kopf:** 4-Byte-Ganzzahl (Little-Endian) mit der entpackten Ausgabelänge. Bei positivem Wert ist die Datei komprimiert.
* **Stopp-Struktur:** Jeder Stopp umfasst exakt 220 Bytes (`00 00 <StadtIndex> <AktionsByte> ...`).
* **Aktions-Bytes:**
  * Bits: 1 Reparatur, 4 Start der Route, 8 Halt auslassen (Spielcode)
  * `0x00`: normaler Halt; `0x05`: Start mit Reparatur
  * `0x09`: Reparatur, aber Halt wird ausgelassen; so schrieb der Konvoiplaner früher den Zielhalt, siehe Abschnitt 3.J
* **Warenbewegungen (Codierung über Preis und Menge):**
  * Preis `0`, Menge positiv: Kontor $\rightarrow$ Schiff (Laden)
  * Preis `0`, Menge negativ: Schiff $\rightarrow$ Kontor (Entladen)
  * Preis positiv, Menge positiv: Schiff $\rightarrow$ Stadtmarkt (Verkaufen)
  * Preis negativ, Menge positiv: Stadtmarkt $\rightarrow$ Schiff (Kaufen)
  * Menge `1_000_000_000` (`-1_000_000_000`): Einstellung „Max“ im Spiel.
* **Kompression:** Verwendet eine Literal-Token-Kodierung (1 Flag-Bit je Byte + 8 Datenbits).
* **Konvoiplaner-Route:**
  * Stopp 1: Regionalhub, normaler Halt `0x00` (alle Waren `-1_000_000_000` $\rightarrow$ alles ins Kontor entladen)
  * Stopp 2: Regionalhub, Start mit Reparatur `0x05` (berechnete Lademengen positiv $\rightarrow$ aus Kontor aufs Schiff laden)
  * Stopp 3: Zielstadt, normaler Halt `0x00` (alle Waren `-1_000_000_000` $\rightarrow$ ins Zielkontor entladen)
  * Stopp 4: Zielstadt, normaler Halt `0x00`, lädt die Rückfracht
  * **„Reste der letzten Lieferung zurückholen“** (Vierstoppsystem der Tippsammlung, 7.5.3.1): Gelieferte Waren werden an Stopp 3 mit `+1_000_000_000` eingeladen und an Stopp 4 mit der Liefermenge ausgeladen. Rohstoffe der eigenen Betriebe sind ausgenommen, damit diese nicht stillstehen. Im Spiel noch nicht geprüft.
  * **Reihenfolge an einem Halt** (Spielcode `0x4D5370` bis `0x4D582A`): Ein Halt läuft zweimal durch die Warenliste, erst verkaufen und ausladen (Menge negativ), danach kaufen und einladen, soweit Laderaum frei ist (`0x5182B0`). Vier Halte genügen deshalb auch für die Reste. An Stopp 3 liegen Lieferung und Reste zugleich an Bord, an Stopp 4 Reste und Rückfracht. `RoutePlanner` rechnet als Rest die Reserve (Lieferung × Reserve ÷ (Umlauf + Reserve)); `PlannedRoute.LargestBarrels` ist das Größte aus Hinfahrt, Tausch am Ziel und Rückfahrt.
  * Ordner des Spiels: bei allen Ausgaben `Save\AutoRoute` (Suchmuster `./save/AutoRoute/*.rou` in englischer, deutscher, französischer und CBS-Programmdatei). `Save\Ein` enthält nur Spielstände. Der Ordner fehlt in frischen Installationen; P3Tool legt ihn beim Öffnen oder Exportieren an.
  * **Exportfilter:** Für Städte, die sich selbst als Regionallager zugeordnet sind (Hub $\rightarrow$ selbe Stadt), wird keine Routendatei generiert.

### B. CSV-Export „Städte-Daten exportieren“ (Format der früheren Android-App)
Über `CsvExporter.cs` werden Spieldaten in ein tabellarisches Format (`Input_Data_Export.csv`) überführt:
* 40 Spalten für Hansestädte.
* Zeilen für Präsenz auf Karte, 4 Bevölkerungsgruppen, Produktionsvorzeichen (`+`/`-`), Betriebsanzahlen.
* Saisonkennzeichnung in Spalte `AQ` (`x` bei aktiver Jahreszeit).
* Mitarbeiter je Betrieb: 30 (außer Ziegelei und Pechkocher mit je 15).

---

## 7. Akustische Mauerbau-Erinnerung

`WallBuildingReminder` (`ReminderSoundMonitor.cs` & `WallBuildingSchedule.cs`) überwacht das Spieldatum im Hintergrund (Prüfzyklus: 250 ms) und erzeugt einen Signalton (`ReminderTone.cs`), wenn ein Mauerbau-Erinnerungstag beginnt (jeweils 1 Tag vor dem Mauerbau-Event); beim Vorspulen übersprungene Tage zählen mit. Vom Nutzer im Spiel gehört (Abend des 22.04.1308). `Console.Beep` ist ungeeignet: Es läuft über die Systemsounds und bleibt stumm, wenn sie im Lautstärkemixer von Windows abgeschaltet sind. In P3Tool lässt sich der Ton unter „Einstellungen“ abschalten (`IsEnabled`); die Mauerbau-Tage stehen auch bei den Terminen im „Handlungsbedarf“.

Die Überwachung läuft sowohl in der Diagnose-Konsole (`Diagnostic.csproj`, nur im Menü ohne CLI-Befehl) als auch in der WPF-Hauptanwendung (`P3Tool.exe` / `GamePollingService.cs`). Sie verbindet sich automatisch mit dem Spielprozess (`TryAttach`), erkennt die GameWorld-Adresse selbstständig und bindet sich sauber an den Lebenszyklus der jeweiligen Anwendung an.

**46 feste Erinnerungstage im Jahr (keine Schaltjahre, gilt für alle Spieljahre):**
* Januar: 08., 16., 24.
* Februar: 01., 09., 17., 25.
* März: 05., 13., 21., 29.
* April: 06., 14., 22., 30.
* Mai: 08., 16., 24.
* Juni: 01., 09., 17., 25.
* Juli: 03., 11., 19., 27.
* August: 04., 12., 20., 28.
* September: 05., 13., 21., 29.
* Oktober: 07., 15., 23., 31.
* November: 08., 16., 24.
* Dezember: 02., 10., 18., 26., 31.

---

## 8. Build- & Ausführungsbefehle

### A. Kompilierung
* **Gesamtlösung bzw. Kernprojekte bauen:**
  ```powershell
  dotnet build src\Diagnostic\Diagnostic.csproj
  dotnet build src\P3Tool\P3Tool.csproj
  ```
* **Rechenformeln prüfen (ohne Spiel):**
  ```powershell
  dotnet run --project src\Tests\Tests.csproj
  ```

### B. Anwendungen starten
* **WPF-Hauptanwendung starten:**
  ```powershell
  dotnet run --project src\P3Tool\P3Tool.csproj
  ```
* **Interaktive Diagnosekonsole starten:**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj
  ```

### C. Nützliche CLI-Befehle (Diagnostic)
Die Konsolen-App (`src/Diagnostic/Diagnostic.csproj`) stellt gezielte Befehle zur Speicherprüfung bereit:

* **Stadtkassen aller aktiven Städte ausgeben:**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj -- --town-money
  ```
* **Facility-Einträge sowie Fisch-/Tranwerte ausgeben (optional nur eine Stadt):**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj -- --facility-probe [Stadtname]
  ```
* **Spielzeitwerte zu Kalendertagen suchen:**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj -- --date-probe 30.04.1302 04.02.1303
  ```
* **Text im Spielspeicher suchen und Zeiger darauf anzeigen (zum Auffinden von Textlisten):**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj -- --text-probe "Adriane"
  ```
* **Schiffspool auflisten:**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj -- --ship-list
  ```
* **Gezielte Schiffsprüfung nach Name:**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj -- --ship-probe "Schiffsname"
  ```
* **Datensätze nach dem Feldkatalog ausgeben (ohne Angabe: Liste der Datenarten):**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj -- --raw-probe [Datenart [Suchtext]]
  ```
* **Spielzeit- und Jahresberechnung analysieren:**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj -- --year-probe
  ```
* **Geldprüfung nach Werten:**
  ```powershell
  dotnet run --project src\Diagnostic\Diagnostic.csproj -- --money-probe <Spielergeld> <BürgermeisterstadtId> <Stadtgeld> <NiederlassungId> <Stadtgeld>
  ```
