# P3Tool - Entwicklungs-Roadmap

Projekt zur automatischen Echtzeit-Datenauslesung und Konvoiplanung für **Patrizier 2 Gold / Patrician 3** unter Windows 10/11.

---

## 🧭 Meilensteine & Fortschritt

### [x] Meilenstein 1: Speicherzugriff & Datenverifikation `[ABGESCHLOSSEN]`
- [x] Projekt- und Dokumentationsstruktur anlegen (`ROADMAP.md`, `PROJECT_NOTES.md`)
- [x] Schlanken C# P/Invoke Memory-Reader erstellen (ohne externe Rust/C-DLLs)
- [x] Automatische Erkennung des Spielprozesses (`Patrician3`, `Patrizier 2`, etc.)
- [x] GameWorld-Adresse über Modulbasis + RVA auflösen (bekannte Patrician-3-Adresse)
- [x] GameWorld-Grunddaten auslesen (Tag, Monat, rohe Spielzeit, Städte- und Kontoranzahl)
- [x] Spieljahr aus Spielzeit-Rohwert ableiten (365 Tage/Jahr, 256 Rohwerteinheiten/Tag; 1306/1307 und 04.08. nach Vorspulen abgeglichen)
- [x] Einwohnerdaten je Stadt auslesen (Reiche, Wohlhabende, Arme, Bettler)
- [x] Stadtlager sowie tägliche Produktion und Verbräuche für 24 Waren auslesen
- [x] Produktions-/Facility-Daten und Mitarbeiterdaten der Spielerbetriebe auslesen
- [x] Stadtkassen bei Town-Offset `+0x700` für alle im aktiven Spielstand vorhandenen Städte lesen (25 Städte; Lübeck 74.529 und Memel 29.314.394 pausiert bestätigt)
- [x] Gelesene Stadt-, Waren- und Betriebsdaten im laufenden Spiel und über Spielstände hinweg verifizieren
- [x] Mauerbau-Ton bei Tageswechsel auf den Erinnerungstag
- [x] Overlay-Versuch eingestellt; Details und fehlgeschlagene Ansätze siehe `PROJECT_NOTES.md`

### [ ] Meilenstein 2: Weitere Speicherstrukturen erforschen & verifizieren `[ABGLEICH AUSSTEHEND]`
- [x] Händlerliste und Händler-IDs vollständig erfassen; Spieler und Computer-Gegner eindeutig unterscheiden *(technisch in `GameReader.ReadMerchantList()` umgesetzt; in zwei Partien mit dem Spiel abgeglichen; Händler ohne sichtbares Kontor über `+0x118` erkannt)*
- [x] Namen der Computer-Gegner finden und gegen die sichtbaren Spielnamen verifizieren *(Dereferenzierung über `+0xE4`/`+0xE8`; stichprobenartig in zwei Partien bestätigt)*
- [x] Alle Kontore je Stadt auslesen und eindeutig dem jeweiligen Händler zuordnen *(technisch über `Town +0x784` / `Office +0x2C4/+0x2CA`; stichprobenartig in zwei Partien bestätigt)*
- [x] Spieler-Goldbestand im Händlerarray finden und nach automatischem Handel am selben Offset erneut verifizieren (Händlerindex 36, Array `+0xE340`; 428.933 → 420.581)
- [x] Stadtkassen aller vorhandenen Städte bei Town-Offset `+0x700` auslesen; Lübeck und Memel mit sichtbaren Werten verifiziert
- [x] Marktpreise je Stadt und Ware: Kauf- und Verkaufspreis werden wie im Spiel aus Bestand und Preisschwellen berechnet; Markierung hoher Preise / Mangel noch offen
- [x] **Welt-, Spieler- & Politikdaten erforschen:**
  - [x] Hansevorsitzender, nächste Hansewahl, nächste Bürgermeisterwahl (Heimatstadt & je Stadt)
  - [x] Geburtsdatum und Alter des Spielers (`Merchant +0x10`)
  - [x] Ehepartner (Name, Geburtsdatum, Alter, Heimatstadt), Hochzeitsdatum und Kinder (Name, Tochter/Sohn, Geburtsdatum, Alter), auch in der Händler-Übersicht
  - [x] Heirat mit Porträt: Ansehensbonus des Ehepartners, Stand der Vermittlung, alle möglichen Ehepartner (Ablauf eines Angebots noch nicht im Spiel beobachtet)
  - [x] Spielerdaten: Bürgermeister/Vorsteher von Stadt, Hansevorsitzender (ja/nein), angenommener Hanseauftrag
  - [x] Kontorverwalter (Anzahl & Städte)
- [x] **Erweiterte Stadtdaten erforschen:**
  - [x] Bürgermeister je Stadt, nächste Wahl
  - [x] Auslieger je Stadt
  - [x] Stadtausbau (Straße, Brunnen, Schule, Mauer, …)
  - [x] Häuser-Auslastung je Stadt (inkl. Schwellwert für hohe Auslastung)
  - [x] Gesamtanzahl aller Betriebe je Stadt (nicht nur eigene Spielerbetriebe)
- [x] **Tran-/Fischer-Effizienz prüfen:** klären, ob `WhaleOil` im Speicher getrennt von `FishermansHouse` (`+0x840`, Typ `0x05`) hinterlegt ist, ob doppelte Facility-Einträge überschrieben werden und welcher Effizienzwert für den Fischerverbrauch bzw. den Android-Export korrekt ist *(mit `--facility-probe` geklärt: kein eigener Tran-Eintrag, keine Duplikate, Fischer-Wert gilt für Fisch und den Verbrauch; Tran ist laut Spielanzeige in Bergen effizient, Marker korrigiert)*
- [x] **Mitarbeiterfelder der Spielerbetriebe prüfen:** klären, was die drei Felder `MA 1 (+0x0A)`, `MA 2 (+0x0C)` und `MA 3 (+0x0E)` im `Business`-Datensatz bedeuten und welcher der drei Werte in der **Betriebe**-Ansicht (und für die Betriebszählung) sinnvoll angezeigt werden soll
- [x] Schiffsstruktur und Schiffslisten erforschen: Typ, Ausbaustufe, Name, Besitzer, Standort, Zustand, Laderaum, Warenwert
  - [x] Zustand, Laderaum und Warenwert mit der Spielanzeige abgleichen (Warenwert bis auf Rundung)
  - [x] Bewaffnung, Entermesser und Ankunftszeit (mit der Spielanzeige abgeglichen)
  - [x] Autoroute je Schiff samt Reparaturhafen; der Wartungswert `+0x3E` ist untersucht und wird nicht angezeigt, siehe `PROJECT_NOTES.md`
- [x] **Kapitäne & Werte** je Schiff erforschen
  - [x] Werte mit der Spielanzeige abgleichen (Wochenlohn an drei Schiffen, Fähigkeiten abgerundet)
- [x] Schiffs-Ladung je Schiff erfassen und mit sichtbarem Laderaum vergleichen
- [x] Konvois und deren Schiffszugehörigkeit, Ziel-/Routeninformationen und Status erforschen
- [x] Handelsrouten und gespeicherte Anlauf-/Lade-/Entladeanweisungen erfassen, sofern sie im Spielzustand vorliegen
- [x] **Kneipen-Einträge erforschen:** Personen und Aufträge in Kneipen (für spätere Suche)
- [x] **Weitere Themen aus der P3-Insights-Doku** (`p3modding.github.io`; Angaben vor dem Einbau mit dem Spiel abgleichen, Anhaltspunkte in `PROJECT_NOTES.md`, Abschnitt „Noch nicht geprüfte Hinweise“):
  - [x] Bürgerzufriedenheit je Stadt (`Town +0x300`)
  - [x] Ansehen und Rang jedes Händlers je Stadt, Firmenwert, fehlende Werte bis zum nächsten Rang
  - [x] Stadtereignisse: Belagerung, Blockade, Piratenangriff, Hungersnot, Pest, Feuer, zugefrorener Hafen
  - [x] Steuern je Stadt: Kopfsteuer und Sondersteuer
  - [x] Matrosen: eigener Matrosen-Ruf und verfügbare Matrosen je Stadt
  - [x] Werften: mögliche Qualitätsstufe je Schiffstyp, Materialbedarf, ungefährer Baupreis
  - [x] Anstehende Termine: Feste, Ratssitzungen, Kreditrückzahlungen, Hochzeiten, Ermittlungen, Rückkehr von Expeditionen
  - [x] Rathaus-Aushänge (Preisgarantien, Lieferprämien) und Erlass des Landesfürsten
  - [x] Überschuss: Waren, von denen in einer Stadt durch zu hohen Vorrat ein Teil verschwindet
- [x] Für noch unerforschte Datenstrukturen Adressen/Offsets, Version, Validierungsfälle und bekannte Grenzen in `PROJECT_NOTES.md` dokumentieren
- [x] Unbekannte oder nicht vorhandene Werte ausdrücklich als nicht verfügbar behandeln, nicht als Null interpretieren

- [ ] **Abgleich mit der Spielanzeige** (vom Nutzer): an Stichproben bestätigt sind Eldermann, Bürgermeister, Stadtherr, Wahltermine, Kopfsteuer, Brunnen, Reparaturhäfen, Kapitäne in Kneipen, Beschäftigte, der Baupreis der Schnigge, Hanseaufträge, Kontorverwalter (Stufe und Kosten der Vorwoche), Rang, Firmenwert, Auslieger, Stadtausbau, Belegung, Kneipengäste, Laderaum und Beladung der Konvoischiffe, Rathaus-Aushänge, Erlass des Landesfürsten, der Rechner für Handelsmengen sowie Preis, Termin, Gäste und Warenverbrauch eines Festes. Kreditangebote, ein vorhergesagter Ausfall, die Pfändung und die Anzeige zum geöffneten Kreditgesuch sind ebenfalls bestätigt. Noch offen: Bestechung

Jeder Punkt dieses Meilensteins ist zunächst ein **Erkundungsziel**, keine bestätigte
Zusage, dass das Spiel die Information in allen Versionen speichert oder dass sie
ohne zusätzliche Interpretation direkt auslesbar ist. Als verifiziert gilt ein Feld
erst nach Abgleich mit mehreren sichtbaren Spielzuständen und – soweit möglich –
Spielständen.

---

### [x] Meilenstein 3: Berechnungs-Kern (Portierung der Android-Logik) `[ABGESCHLOSSEN]`
- [x] Laden und Validieren der 40x40-Distanzmatrix (`DistanceMatrixRepository`)
- [x] Portierung der Schiffsfaktoren und Beladungsformel
- [x] Verbrauchsdaten ausgelesen (Bürger- und Gewerbeverbrauch)
- [x] Berechnungslogik (heute `SupplyPlanner` und `SeaTravel`):
  - Wöchentlicher Verbrauch pro Stadt
  - Umlaufdauer (Fahrzeit + Liegezeit)
  - Konvoibedarf / Zu ladende Mengen
- [x] **Waffen ausschließen:** Schwert, Bogen, Armbrust und Muskete bei den berechneten Lademengen im Konvoiplaner nicht berücksichtigen
- [x] **Unzugeordnete / selbst zugeordnete Städte ausschließen:** keine mitzunehmende Menge berechnen, wenn eine Stadt keinem Zentral-/Regionallager oder sich selbst zugeordnet ist
- [x] **Tran-/Fischer-Effizienz** nach Verifikation (Meilenstein 2) in der Berechnung und im Export absichern
- [x] Automatisierte Tests / Validierung gegen im Spiel sichtbare Werte *(`src/Tests`, ohne Spiel ausführbar)*

---

### [x] Meilenstein 4: Grundgerüst der Windows-Anwendung (WPF .NET 8) `[ABGESCHLOSSEN]`
- [x] WPF-Grundgerüst mit MVVM, Navigation und Statusbereich (`src/P3Tool`)
- [x] Abruf vorhandener Stadtdaten auf Knopfdruck; Live-Aktualisierung ist optional in den Einstellungen
- [x] Einstellungsverwaltung (Speichern von Hub-Zuordnungen und Konvoi-Konfigurationen unter `%LOCALAPPDATA%\P3Tool\convoy-settings.json`)
- [x] **Verbindungsdiagnose & Fallback:** Log-Meldungen der `GameWorld`-Erkennung, erneuter Verbindungsversuch und (optional) manuelle Eingabe der `GameWorld`-Adresse (hex) für unbekannte Spielversionen
- [x] **Spielversionen:** Englische, deutsche (German Patch, CBS) und französische Ausgabe automatisch erkennen, auch mit WideScreen/ResChanger
  - [x] CBS-Ausgabe mit ResChanger (`newPatrizier.exe`, 1920×1080, deutsch) im laufenden Spiel geprüft
  - [x] Breitbild: für P3Tool ohne Bedeutung (nur 19 Bytes im Programm geändert, Adressen gleich); mit ResChanger in 1920×1080 geprüft, P3WideScreen selbst nicht eigens gestartet

---

### [ ] Meilenstein 5: Benutzeroberfläche & Kern-Features (`P3Tool.exe`) `[ABGLEICH AUSSTEHEND]`
- [x] **Übersicht:**
  - [x] Übergeordnete Welt-/Kartendaten (Gesamtbevölkerung, Anzahl Städte, Schiffe, Händler, Kontore, Stadtkassen, Datum, Jahreszeit *[bereits angezeigt]*; Hansevorsitzender, nächste Hansewahl, nächste Bürgermeisterwahl in Heimatstadt)
  - [x] Spielerdaten (Name, Kontostand, Heimatstadt, Anzahl Schiffe, Anzahl Kontore, Kontore in, Anzahl Betriebe, Geburtsdatum und Alter, Ehepartner, Kinder *[bereits angezeigt]*; Bürgermeister/Vorsteher von Stadt, Hansevorsitzender ja/nein, angenommener Hanseauftrag, Kontorverwalter)
- [x] **Stadt-Übersicht** *(umbenannt von „Städte“)*:
  - [x] Städte durchschaltbar / auswählbar (mit Stadt-ID und Einwohnerzahl)
  - [x] Stammdaten & Politik: Bürgermeister, nächste Wahl, Stadtkasse (`+0x700`) *[bereits angezeigt]*, Auslieger, Ausbau (Straße, Brunnen, Schule, Mauer, …)
  - [x] Bevölkerung (Reiche, Wohlhabende, Arme, Bettler, Gesamt), Zufriedenheit und am meisten fehlende Waren *[bereits angezeigt]* & Häuser-Auslastung (mit Markierung hoher Auslastung)
  - [x] Eigene *[bereits angezeigt, inkl. Lesefehler-Anzeige]* und gesamte Betriebe je Stadt
  - [x] Waren-Detailtabelle: Vorrat *[bereits angezeigt]*, Kauf-/Verkaufspreis *[bereits angezeigt]*, Markierung hoher Preise / Mangel, Produktion/Woche *[bereits angezeigt]*, Verbrauch/Woche (Bürger & Betriebe) *[bereits angezeigt]*, Effizienz-Marker (`+` / `−`, 100 % / 75 %) *[bereits angezeigt]*
  - [x] Button **„Städte-Daten exportieren“** direkt unter „Jetzt aktualisieren“
- [x] **Städte-Vergleich** *(umbenannt von „Hanse“)*:
  - [x] Mehrere Vergleichsansichten über alle Städte für jeweils eine Kennzahl (Vorrat, Preise, Stadtkassen, Produktion, Bürger-/Betriebeverbrauch, Effizienz, Bevölkerung, Zufriedenheit, eigene Betriebe *[alle bereits umgesetzt]*, gesamte Betriebe, Häuser-Auslastung, Politik, Ausbau, Werften)
- [x] **Händler-Übersicht** *(umbenannt von „Computer-Gegner“)*:
  - [x] Kontostand, Heimatstadt, Kontore in
  - [x] Anzahl Schiffe – aufklappbar: Schiffsnamen und -daten
  - [x] Anzahl Betriebe insgesamt – aufklappbar: Art, Anzahl und Stadt
- [x] **Betriebe:**
  - [x] Detailtabelle (Stadt, Betriebstyp, Anzahl, `MA 1/2/3`, Effizienz) mit Stadt-/Typ-Filter und Summen nach Betriebstyp
  - [x] Klären, welcher der drei Mitarbeiterwerte (`MA 1`, `MA 2`, `MA 3`) an dieser Stelle sinnvoll angezeigt werden soll (siehe Meilenstein 2)
- [x] **Schiffe-Übersicht:**
  - [x] Grundtabelle (Index, Name, Händler, Konvoi-ID, Status, Position, Ladung, Ziel-/Letzter Hafen) und CSV-Export
  - [x] Kapitän mit Werten ergänzen (Name, Alter, Handel, Navigation, Kampf), dazu Matrosen und Wochenlohn
  - [x] Typ, Ausbaustufe, Zustand, Laderaum, Beladung, Warenwert, Bewaffnung, Entermesser und Ankunft
- [x] **Rechner** (Formeln aus der P3-Insights-Doku):
  - [x] Gesamtpreis für größere Handelsmengen (Kauf und Verkauf)
  - [x] Sichere Kredithöhe je Rang des Schuldners
  - [x] Warenbedarf für Feste
  - [x] Höhe von Bestechungen
- [x] **Kneipen-Suche:** Suche nach bestimmter Person oder bestimmtem Auftrag in Kneipen
- [x] **Konvoiplaner mit Routen-Export:**
  - [x] Zielhalt exportierter Routen wird nicht mehr ausgelassen (Kennzeichen `0x00` statt `0x09`, siehe `PROJECT_NOTES.md`, Abschnitt 3.J)
  - [x] Lademengen ohne Waffen und ohne Städte, die keinem oder sich selbst als Lager zugeordnet sind
  - [x] **Routen-Dateinamen anpassen:** `[yy][MM][dd]-[Hub3]-[Ziel3].rou` (letzte zwei Ziffern Jahr, zwei Ziffern Monat, zwei Ziffern Tag, erste drei Buchstaben Regionallager, erste drei Buchstaben Zielstadt); bei Namenskollision Suffix `0`, `1`, … anhängen (statt Überschreiben)
  - [x] Routenübersicht (gespeicherte Handelsrouten und Anweisungen, nach Verifikation)
- [x] **Einstellungen:** Aktualisierungsverhalten, Anwendungseinstellungen & ggf. Verbindungsdiagnose
- [x] **Datenbrowser:** Technische Live-Infos und Speicheradressen (Modul-Basisadresse, `GameWorld`-Adresse, `Städte-Basisadresse`, `Kontore gesamt`, Speicheradresse je Stadt)
- [x] **Exporte:**
  - [x] **CSV-Export „Städte-Daten exportieren“** (`CsvExporter` mit `Input_Data_Export_Form.csv`):
    - Einwohnerzahl, Anzahl Betriebe, Effizienzen und Jahreszeit
    - Zusätzlich: Auswahl `isHub` / Regionallager (**Zeile 6**) und Zuordnung zum Zentral-/Regionallager (**Zeilen 54–93**)
    - Zielordner: `Exports`
    - Dateiname: `[yy][MM][dd]-TownData.csv`; bei Namenskollision Suffix `0`, `1`, … anhängen
  - [x] **Gesamt-Tabellenexport:** Export aller Werte für ausgewählte Menüs in ein Tabellen-Dokument (`.xlsx`) mit jeweils separatem Tabellenblatt pro Menü (`Exports\[yy][MM][dd]-Gesamtexport.xlsx`, Kollisions-Suffix `0`, `1`, …)

Die Navigation enthält aktuell die Einträge **Übersicht**, **Konvoiplaner**,
**Städte-Vergleich**, **Stadt-Übersicht**, **Betriebe**, **Händler-Übersicht**,
**Schiffe**, **Routen & Konvois**, **Kneipen-Suche**, **Rechner**, **Datenbrowser**
und **Einstellungen**.

---

### [x] Meilenstein 6: Feinschliff & Bereitstellung `[ABGESCHLOSSEN]`
- [x] Behandeln von Grenzfällen (Spiel minimiert, Spielstand neu geladen, Prozess-Neustart, Jahreszeitenübergang)
- [x] Build als eigenständige, installationsfreie `.exe` (Single-File Publish: `src\P3Tool\Properties\PublishProfiles\SingleFile.pubxml`)
- [x] Dokumentation & Übergabe (`README.md`, aktualisierte `ROADMAP.md`)

---

### [ ] Meilenstein 7: Aufgabenliste vom 27.12.2026 `[ABGLEICH AUSSTEHEND]`

**Neue Angaben**
- [x] Kirche: Nahrungsspenden für die Bettler je Ware und Stufe (bis „überaus großzügig“)
- [x] Kirche: noch nötiges Geld bis zum nächsten Ausbau
- [x] Mangel und Überschuss je Ware hanseweit und je Region (Regionallager mit zugeordneten Städten), mit Mauerbau (12 Teile je Woche und Stadt, je 10 Ziegel, 1 Holz, 1 Eisenware) und Winter
- [x] Kredite: vergebene, vergebbare, aufgenommene, aufnehmbare; mögliche Anteilsgeschäfte
- [x] Tabellen: Spalten ein- und ausblenden
- [x] Mauerbau-Erinnerung in den Einstellungen ein- und ausschalten
- [x] „Roheisen“ heißt „Eisenerz“

**Todo-Übersicht (neue Seite „Handlungsbedarf“)**
- [x] Wichtige Lagen: Mangel, Pest, zugefrorener Hafen, Belagerung
- [x] Nötige Ausbauten: Mauer, Verteidigung (nur selbst verwaltete Städte), Kirche, Spital, Schule, Kapelle, Münze, Landhandel
- [x] Termine mit Filter nach Art; eigene Wahlen und Sitzungen rot; Mauerbau-Tage; Expeditionen auch von Gegnern
- [x] Sichtbare Piraten
- [x] Freie Kapitäne
- [x] Volle Wohnhaustypen (ab 95 %, einstellbar)
- [x] Nicht ausgelastete Betriebe (unter 92 %, einstellbar)
- [x] Eingetroffene Importe
- [x] Weniger als ein Wochenvorrat für Betriebe
- [x] Wenig Pech für Pechnasen
- [x] Wenige Stadtwachen
- [x] Stadtkasse zu niedrig *(geklärt: Der Warenkauf läuft nicht über die Stadtkasse, Mangel entsteht dadurch nicht. Gewarnt wird, wenn die Kasse unter einen Wochensold der Garnison fällt)*
- [x] Städte ohne versorgenden Konvoi
- [x] Schiffe mit unbekanntem Status
- [x] Sehr niedriges Wohlwollen eines Landesfürsten *(geklärt: Ja, es kündigt eine Belagerung an; Geldgeschenke und Warenlieferungen wenden sie ab)*

**Übersicht**
- [x] Nächste Bürgermeisterwahl entfernen
- [x] Besondere Lage, Termine und Hanseaufträge in die Todo-Übersicht verschieben
- [x] Eigene Kontore „… von [Städte]“

**Konvoiplaner**
- [x] Städte für den Routen-Export auswählen
- [x] Benötigter Laderaum je Stadt als Summe in Fass

**Städte-Vergleich**
- [x] Schnäppchen und Überschuss grün, Mangel rot
- [x] Hex-Code bei „Stadtkasse“ entfernen
- [x] Verbrauch und Produktion getrennt nach Bürgern, eigenen, städtischen und gegnerischen Betrieben sowie zusammen
- [x] Effizient grün, ineffizient gelb, ohne Produktion leer
- [x] Häuser-Auslastung mit Anzahl und Verhältnis der Häuser
- [x] Klären, warum viele Städte keinen Bürgermeister zeigen
- [x] Landhandel „-“, wo nicht möglich
- [x] Stadtmauer: vorhandene Stufe und Stufe(n) im Bau mit Prozent
- [x] Waffen beim Waffenschmied

**Stadt-Übersicht**
- [x] Kirche und Stadtmauer mit Stufe 1 bis 3 und „im Bau“
- [x] Hafen- und Torverteidigung „… von … Geschützen“
- [x] Beschäftigte rot bei Unterbesetzung, eigene und gegnerische getrennt
- [x] Stadt-ID weniger auffällig
- [x] „Überschuss“ grün
- [x] Verbrauch und Produktion getrennt wie im Städte-Vergleich
- [x] Festtag, wenn man das Fest jetzt ankündigt (Vorhersage vor der Ankündigung)
- [x] Angekündigtes Fest mit Warenbedarf (ausklappbar)
- [x] Landhandel nur zeigen, wo möglich
- [x] Wahlprognose: Platz 1 bis 4 mit Stimmanteil
- [x] Landesfürst: Lieferverträge, Verkaufsmöglichkeit und Wohlwollen in eigenem Bereich
- [x] Stadtrat: mögliche Anträge, wahrscheinlicher Ausgang mit und ohne Bestechung, Abstimmungstag
- [x] Badhaus: wer gerade da ist und ab wann ein neuer Besuch lohnt (Stadt-Übersicht, Städte-Vergleich, Hinweis „Anklage“)
- [x] Garnison: Größe, Zusammensetzung, beschlossene und mögliche Höchstgröße
- [x] Waffen beim Waffenschmied

**Weitere Seiten**
- [x] Schiffe: ausgewählte Schiffe auf einer Karte zeigen
- [x] Kneipen-Suche: Gäste auswählen und farbig markieren

**Klären**
- [x] Verschwinden der 60 Eisenwaren auf der Expedition *(geklärt: Übersee-Orte kaufen bestimmte Waren automatisch, der Erlös fließt in die Expeditionskasse)*
- [x] Vom Nutzer festgelegt: Der Datenbrowser bleibt so, wie er ist
- [x] Liste weiterer möglicher Funktionen
- [x] Mit dem Spiel abgeglichen: Ratsabstimmung, Garnison (Truppen, genehmigte Größe, Sold je Woche), Waffenschmied, Kirchengeld und Baubeginn, Armenspeisung (auch bei unzufriedenen Armen), Kreditangebote, Anteilspreise, Landesfürst mit Lieferverträgen
- [ ] Ausgang eines automatischen Seekampfs vorhersagen, solange das Entscheidungsfenster offen ist (Grundlagen in `PROJECT_NOTES.md`; dafür müsste P3Tool den Kampf aus einer Kopie des Speichers selbst durchrechnen)
- [ ] Neue Werte mit der Spielanzeige abgleichen: Wahlprognose und Preise des Landesfürsten, Tag der drohenden Belagerung
- [x] Vom Nutzer festgelegt: „Spieler-verwaltete Städte“ sind nur Städte, in denen er Bürgermeister oder Stadtherr ist

### [ ] Meilenstein 8: Aufgabenliste nach dem 27.12.2026 `[ABGLEICH AUSSTEHEND]`

- [x] Klären: Um wie viel steigt das Ansehen durch ein Fest? *(höchstens 1,5, wenn alle 6 Festwaren reichen; steht im Fest-Rechner)*
- [x] Handlungsbedarf: alle Städte auflisten, in denen der Spieler noch kein Kontor hat
- [x] Klären: Warum fehlt in manchen Städten der Bürgermeister, obwohl das Spiel einen anzeigt? *(Lesefehler von P3Tool, behoben)*
- [x] Prüfen: Stimmen die Fahrzeiten zwischen den Städten im Konvoiplaner? *(nein, im Mittel 26 % zu lang; P3Tool rechnet jetzt wie das Spiel)*
- [x] Konvoiplaner: Mitnahmemenge je Ware für die Vollversorgung der Region, auch wenn mehrere Städte die Ware herstellen
- [x] Empfehlung, welche Betriebe für die Vollversorgung noch fehlen, mit gleichmäßig verteilten Mitarbeitern
- [x] Ausgleich zwischen den Regionen, weil nicht jede Region jede Ware herstellt
- [x] Danach: Ist das Spiel vollständig entschlüsselt? Lücken benennen und entschlüsseln *(nicht vollständig; alles für P3Tool Nützliche ist gefunden, der Rest steht in `PROJECT_NOTES.md`, Abschnitt 3.M)*
- [x] Stadt-Übersicht: eigenes Kontor mit Verwalteranweisungen, Wochenabrechnung, Lagerraum und Mietern
- [x] Stadt-Übersicht: Einnahmen und Ausgaben der Stadtkasse, dieser und letzter Monat
- [x] Kontorabrechnung (Lübeck) und Stadtkasse des laufenden Monats (Memel) mit der Spielanzeige abgeglichen; Prognose des Spiels ergänzt
- [x] Verwalteranweisungen mit der Spielanzeige abgeglichen
- [ ] Fahrzeiten mit der Spielanzeige abgleichen
- [x] Neue Routen-Dateien mit Rückfracht im Spiel getestet (vom Nutzer bestätigt)
- [x] Vom Nutzer festgelegt: „gleichmäßig verteilt“ heißt gleich viele Arbeitsplätze je Stadt

### [ ] Meilenstein 9: Antworten vom 27.12.2026 und Verlauf `[ABGLEICH AUSSTEHEND]`
- [x] Neue Betriebe nach Arbeitsplätzen je Stadt verteilen, unabhängig von der heutigen Einwohnerzahl
- [x] Handlungsbedarf: Heimatstadt zählt nicht mehr von selbst als verwaltet
- [x] Pechverbrauch einer Belagerung aus dem Spielcode ermittelt und an zwei echten Belagerungen geprüft; 40 Fass Vorrat für jede Stadt
- [x] Betrag zum Freikaufen einer belagerten Stadt auf der Städteseite (aus dem Spielcode)
- [x] Belagerung im Landesfürsten-Bereich: Truppen, Tor, Ramme, Torgeschütze, Restdauer und Empfehlung (Abwarten, Ausfall, Freikauf)
- [x] Nachrüsten der Stadtwache empfehlen, wenn es eine Niederlage noch abwendet; sonst den Hinderungsgrund nennen
- [x] Vorhersage einer Belagerung bei offenem Tor im Spiel abgleichen
- [x] Vorhersage nach einem Ausfall im Spiel abgleichen
- [x] Eigener Beitrag zur nächsten Stadtmauer in der Stadt-Übersicht, auch vor dem Antrag (an drei echten Briefen geprüft)
- [x] Ratsabstimmung im Spiel bestätigt: Sondersteuer, Kopfsteuer, Stadtmauer und Stadtwache (auch bei Belagerung)
- [x] Ratsabstimmung: eigene Stimmen je Rang im Spielcode bestätigt, Hinweis auf persönliche Abstimmung
- [x] Freikauf-Betrag und Pechverbrauch einer Belagerung mit Pechnase im Spiel abgleichen
- [x] Verlaufsstatistik des Spiels für Städte und Händler vollständig auslesen
- [x] Eigene Aufzeichnung für Preise, Stadtkasse, Ansehen, Stadtwache, Belegung und Landesfürsten
- [x] Seite „Verlauf“ mit Grafiken und Tabelle, auch im Excel-Export
- [x] Einwohner gesamt und nach Gruppen in einem Thema; Ereignisse auch an nicht aufgezeichneten Tagen, Lücken gestrichelt
- [ ] Verlauf mit den Grafiken des Spiels vergleichen

### [ ] Meilenstein 10: Alle Spieldaten beschreiben und anzeigen `[ABGLEICH AUSSTEHEND]`
- [x] Feldkatalog, der jedes Byte aller Datensätze beschreibt, mit Prüfung auf Lücken
- [x] Datenbrowser mit sämtlichen Datensätzen, Suche und Angabe, wie sicher die Bedeutung ist
- [x] Tägliche Warenimporte der Städte entdeckt und in Warenbilanz und Stadt-Übersicht übernommen
- [x] Hungersnot, Belagerung, Ruhm, Zuverlässigkeit, verbotene Städte und Handelsgewinn der Autorouten auf den passenden Seiten
- [ ] Übrige offene Bytes klären, vor allem in seltenen Brief- und Terminarten
- [ ] Laufende Seekämpfe, Fernhandelskette und Zusatzdaten der Computer-Händler: brauchen einen Spielstand, in dem sie vorkommen
- [ ] Neue Angaben mit der Spielanzeige vergleichen

### [ ] Meilenstein 11: Konvoiplaner verständlicher `[ABGLEICH AUSSTEHEND]`
- [x] Rückfracht: Anweisungen für die Kontorverwalter mit Höchstpreis und Lagerbestand; Routen laden auch die gekaufte Menge
- [x] Baustoffe für eine laufende Stadtmauer bleiben immer in der Stadt
- [x] Vollversorgung: jede Region in einem eigenen Bereich, mit dem Beitrag jeder Stadt
- [x] Neue Betriebe: Ziel wählen (nichts vom Markt, volle Städte, möglichst viele Einwohner), je Region ein Bereich
- [x] Kontorverwalter: auch Verkaufsanweisungen, Vorrat für mehrere Umläufe, Vergleich mit der Einstellung im Spiel
- [x] Mauerbau zählt zum Bedarf; offene Teile und kürzeste Restdauer je Stadt
- [x] Bauweise wählbar (organisch, Sechserblöcke, lückenlos) mit Einwohnerzahl je Stadt aus der Stadtkarte
- [x] Ausbaureihenfolge als eigene Liste
- [x] Ausgleich der Regionen nach Route, mit Auslastung, Stopps und Schiff je Lagerpaar
- [ ] Empfohlene Kauf- und Verkaufsanweisungen im Spiel ausprobieren
- [ ] Ausgleichsrouten im Spiel laden und prüfen
- [x] Importe: Regeln aus dem Spielcode, tägliche Importe je Stadt und nächste Gewürzlieferung
- [x] Lieferkarte auf der Seekarte des Spiels, Schiffskarte mit den Symbolen des Spiels
- [x] Ausbaureihenfolge nennt die Betriebe, für die ein Rohstoff gebaut wird; Kontorverwalter alphabetisch mit Trennlinie je Stadt
- [x] Importmengen und Ankunft der Gewürzlieferung bestätigt (Wein in Lübeck gemessen, übrige Importe vom Nutzer freigegeben)

### [ ] Meilenstein 12: Veröffentlichung `[IN ARBEIT]`
- [x] Versionsnummer, Credits und Copyright
- [x] Oberfläche auf Deutsch, Englisch und Französisch mit den Bezeichnungen des Spiels, automatisch nach Spielversion oder fest gewählt
- [ ] Englische und französische Texte von sprachkundigen Spielern gegenlesen lassen
- [x] Design „Pergament und Holz“ mit Schrift, Siegel und Hintergründen aus dem Spielordner
- [x] Briefe nach Kategorie, Gewinn und Verlust der Autorouten, Abschied von Kapitänen, Anklagen
- [x] Konvoiplaner mit Schrittführung, echter Beladung des Konvois, Reservetagen und Rückholung von Resten; Kontorverwalter Stadt für Stadt
- [ ] Route mit „Reste der letzten Lieferung zurückholen“ und den Hinweis „Anklage“ im Spiel prüfen
- [x] Importe und Gewürzlieferungen in Konvois, Kontorverwaltern und Ausgleich der Regionen; Laderaum für zurückgeholte Reste
- [ ] Gewürzkauf in den vier möglichen Zielstädten im Spiel über mehrere Lieferungen beobachten
- [x] Importe an einer zweiten Stelle: Warensymbole auf der Lieferkarte, Mengen beim Zeigen oder Anklicken

### Ideensammlung: mögliche weitere Funktionen

Alles hier ist noch nicht gebaut und braucht vorher eine Entscheidung des Nutzers.

**Handel und Versorgung**
- Handelsvorschläge: beste Einkaufs- und Verkaufsstadt je Ware mit Gewinn, Menge und Fahrtzeit
- Eigene Kontorbestände aller Städte in einer Tabelle, mit Reichweite in Wochen und freiem Lagerraum
- Konvoi-Vorschlag: passende eigene Schiffe für den berechneten Laderaum
- Prüfung der Autorouten: ausgelassene Halte, angehaltene Routen, Preisgrenzen, die nie erreicht werden
- **Vom Nutzer gewünscht:** Arbitrage-Routen innerhalb einer Stadt. Ein Kapitän kauft und verkauft dieselbe Ware abwechselnd in derselben Stadt (Tippsammlung, Kapitel 9.1; Rechenweg in `PROJECT_NOTES.md`)
  - Kapitän und Stadt wählen, die lohnendsten Waren mit Kauf- und Verkaufspreis, nötigem Marktbestand, Laderaum und Gewinn je Durchgang anzeigen
  - Routen-Datei schreiben: ausgelassener erster Halt gegen die ständigen Meldungen, Kaufen, Verkaufen, Überschuss ins Kontor; auf Wunsch zwei gegenläufige Warengruppen
  - Warnen, wenn ein Verwalter dieselbe Ware im selben Preisbereich kauft oder die Stadt zu wenig Vorrat behält
  - Vorher im Spiel prüfen: Dauer eines Halts ohne Fahrt (laut Tippsammlung vier am Tag) und Gewinn einer Proberoute
- Expeditionsplaner: welcher Übersee-Ort welche Ware kauft und anbietet

**Bauen und Wirtschaft**
- Gewinn je Betrieb aus Löhnen, Rohstoffen und Marktpreisen
- Wohnhausplaner: wie viele Häuser je Gruppe für ein Einwohnerziel nötig sind
- Mieteinnahmen und Belegung aller eigenen Wohnhäuser in einer Tabelle (je Stadt schon im Reiter „Kontor“)
- Mauerbauplaner: Bedarf an Ziegeln, Holz und Eisenwaren bis zur fertigen Mauer

**Schiffe und Sicherheit**
- Schiffe mit schlechtem Zustand, ohne Kapitän oder mit zu wenigen Matrosen als weitere Hinweise
- Kampfstärke von Schiffen und Konvois im Vergleich zu gesichteten Piraten
- Verteidigungsfähigkeit einer Stadt bei einer Belagerung
- Fahrspuren und Ziele auf der Seekarte

**Politik und Gegner**
- Aufstiegsplaner: günstigster Weg zum nächsten Rang
- Vergleich mit den Gegnern: Firmenwert, Schiffe, Betriebe und deren Entwicklung

**Programm**
- Windows-Meldung, sobald im Live-Modus ein neuer dringender Hinweis erscheint
- Kleines Fenster mit den dringenden Hinweisen, das vor dem Spiel bleibt
- Eigene Notizen und Erinnerungen je Stadt oder Datum
- Dunkle Darstellung
- Suchfunktion für die vielen Funktionen des P3Tool: Menüpunkte, Reiter, Tabellen und Rechner finden und direkt öffnen
- Eigene Menüpunkte: Seiten aus Funktionen anderer Menüpunkte selbst zusammenstellen
- Aufgezeichnete Live-Werte unter eigenem Namen abspeichern und laden. **GANZ ZULETZT**, erst wenn alles andere auf der
  Roadmap erledigt und geprüft ist. Schon heute bleibt die Aufzeichnung nach dem Schließen erhalten: P3Tool speichert sie
  je Partie selbst in `%LOCALAPPDATA%\P3Tool\Verlauf`. Hier geht es um zusätzliche Sicherungen. Nach dem Laden nur mit derselben Partie und nur mit späterem Spieldatum weiter aufzeichnen.
  Möglicher, deutlich aufwendigerer Ausbau: verschiedene „Zukünfte“ ab einem Zeitpunkt vergleichen

---

## Empfohlenes Vorgehen

1. **Bestehende Daten zuerst absichern:** Datum/Spieljahr, Stadtwerte und Spielerbetriebe
   an einem festen Spielstand mit sichtbaren Spielwerten abgleichen. Das reduziert das
   Risiko, auf unzuverlässige Speicherannahmen aufzubauen.
2. **Händler und Kontore als nächste Grundlage erforschen:** Eine korrekte
   Händler-/Kontorzuordnung ist Voraussetzung, um Gold, Betriebe und später Schiffe
   sauber einem Spieler oder Gegner zuzuordnen. Gegnernamen dabei separat validieren.
3. **Finanz- und Marktdaten einzeln untersuchen:** Erst feststellen, ob Gold pro Händler
   und/oder Stadt sowie Marktpreise tatsächlich im aktiven Speicher liegen; dann Format,
   Einheit und Bedeutung im laufenden Spiel prüfen.
4. **Schiffe vor Routen auslesen:** Zunächst Schiffsdatensätze, Besitzer und Ladung
   verifizieren, anschließend Verknüpfungen zu Konvois untersuchen. Routen und
   Ladeanweisungen zuletzt angehen, da sie wahrscheinlich mehrdeutige Zustände und
   zusätzliche Indizes/Listen enthalten.
5. **Kleine, überprüfbare Schritte liefern:** Pro Datenbereich einen Diagnose-Export
   und Vergleichsfälle erstellen; erst nach erfolgreicher Verifikation die Daten in
   Berechnungskern und WPF-Oberfläche übernehmen.

Neue Startadressen immer für alle drei Programmstände ermitteln (`GameBuild` in
`GameData.cs`). Weitere Versionen (z. B. Steam) werden erst ergänzt, wenn deren
Adressen separat bestätigt sind.
