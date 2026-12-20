# Informationen für Eltern & Lehrkräfte

*English version: [PARENTS.md](PARENTS.md)*

Blocks Beyond the Stars ist ein Familienprojekt — entworfen von einem Vater und seinem zehnjährigen Sohn,
damit Kinder es spielen können, allein oder gemeinsam mit Erwachsenen. Diese Seite sagt klar, was im Spiel
steckt, was nicht, was Online-Spielen bedeutet und welche Schalter Sie als Eltern, Lehrkraft oder
Server-Betreiber in der Hand haben.

> **Noch keine offizielle Alterseinstufung.** IARC-Einstufungen (PEGI / USK / ESRB in einem Fragebogen)
> werden über teilnehmende Stores vergeben, auf denen das Spiel noch nicht ist — das Folgende ist also
> unsere eigene, ehrliche Erklärung, kein zertifiziertes Siegel. Die Vorarbeit für den ersten echten
> Fragebogen liegt bereit ([docs/developer/AGE_RATING_CHECKLIST.md](../developer/AGE_RATING_CHECKLIST.md));
> unsere eigene Einschätzung: Der Inhalt entspricht **PEGI 7 / USK 6**-Terrain (milde Fantasy-Gewalt), mit
> den üblichen Store-Hinweisen „Users Interact" und „User-Generated Content" für den Online-Modus.

## Inhalts-Erklärung

*(Diese Erklärung veröffentlichen wir auch auf Website und Store-Seiten.)*

**Blocks Beyond the Stars ist ein Block-Bau-Weltraumspiel für Familien.** Man erkundet prozedural
erzeugte Planeten, baut Rohstoffe ab, fertigt Ausrüstung, baut Schiffe und Basen, zähmt Kreaturen und
spielt zusammen.

- **Milder Sci-Fi-Kampf, kein Blut.** Spieler können aggressive Tiere, Roboter und comichafte „Banditen"
  mit Werkzeugen und Sci-Fi-Waffen abwehren. Es gibt kein Blut, keine drastischen Darstellungen, keine
  Sterbeanimationen von Menschen — besiegte Kreaturen und Roboter zerfallen schlicht oder fliehen;
  Banditen werden **verjagt, nie getötet**. Handwaffen gibt es in jeder Welt; pro
  Welt lässt sich aber einstellen, wie viel Feindliches es gibt — Planeten-Roboter, Banditen, Weltraumgegner und
  UFOs sind in den Welt-Optionen jeweils einzeln **abschaltbar**, Tiere lassen sich bis auf null herunterregeln.
- **Polizei mit „Schock-Handschellen".** Manche Städte haben eine Polizeistation; ihr Polizist verkauft
  Schock-Handschellen und hängt „Gesucht:"-Aufträge aus. Ein Treffer mit den Handschellen wirft einen Räuber für zwei
  Sekunden um, ein zweiter nimmt ihn fest: ein blauer Blitz mit Funken, und er beamt sich weg wie ein verjagter Bandit.
  Es gibt keinen Schaden, kein Blut und keine Gefängnisszene; festnehmen können die Handschellen nur Räuber, und die
  Polizei-Aufträge gibt es nur in Welten, in denen Banditen eingeschaltet sind.
- **Spielertod ist sanft.** Geht Luft oder Gesundheit aus, wacht man im Med-Bay des eigenen Schiffs
  wieder auf. Andere Spieler bekommen die Gegenstände nicht.
- **Kein Horror.** Höchstens dunkle Höhlen und eine unheimliche Ruine — der Ton des Spiels ist neugierig,
  nicht angsteinflößend.
- **Keine Käufe, keine Werbung, kein Glücksspiel.** Das Spiel ist kostenlos und Open Source. Es gibt
  nichts im Spiel zu kaufen, keine Werbung, keine Lootboxen; die Arcade-Minispiele geben nur
  Wissenspunkte im Spiel.
- **Keine persönlichen Daten nötig.** Zum Spielen braucht es keine E-Mail-Adresse, keinen echten Namen
  und kein Konto über einen selbst gewählten Spielernamen hinaus. Siehe „Daten" unten.
- **Online ist optional.** Der Einzelspieler funktioniert komplett offline (und im Browser). Mehrspieler
  ist etwas, das Sie oder Ihre Kinder bewusst wählen.

## Online spielen — was das bedeutet

Auf einem Mehrspieler-Server kann Ihr Kind anderen Spielern begegnen. Das heißt:

- **Text-Chat und optionaler Sprach-Chat mit Fremden** (auf öffentlichen Servern). Niemand sendet aus
  Versehen: **Sprechen geht nur per gehaltener Taste** (Push-to-Talk), *Zuhören* ist in einem
  lokalen/LAN-Spiel standardmäßig an und lässt sich unter Einstellungen → Sprache abschalten. Öffentlich
  gehostete Welten starten ohne Sprach-Chat, und jeder Server-Betreiber kann ihn ganz abschalten.
- **Nutzererzeugte Inhalte:** Spieler tippen Namen (für sich, Basen, Baken, Kreaturen, Crews,
  Kartenmarker), schreiben kurze Texte auf Holzschilder, bauen frei mit Blöcken und können Designs
  malen. Alles Getippte und Gebaute können andere auf diesem Server sehen.

Was Spieler dort schützt — eingebaut, nicht versprochen:

- Ein **Chat- und Namensfilter** ist standardmäßig aktiv (der Betreiber wählt die Stufe; für
  Familienserver gibt es „streng", und jeder getippte Name und jeder Schildtext läuft durch dieselbe
  Prüfung; in einer strengen Welt wird ein Schild mit einem gefilterten Wort gar nicht erst aufgestellt).
  Wer Schilder aufstellen darf, ist eine Weltregel, und `/reportsign` meldet ein Schild an die Betreiber
  wie `/report` eine Nachricht.
- **`/report`** meldet mit einem Befehl einen Spieler oder eine Nachricht an die Betreiber — auch für
  Kinder in der kostenlosen Browser-Version; auf offiziellen Servern landen Meldungen in einem
  geprüften Posteingang. Niemand wird automatisch bestraft; ein Mensch schaut es an.
- **`/mute <Name>`** blendet Chat und Stimme eines Spielers lokal aus — der andere erfährt es nicht.
- Betreiber können einen Spieler serverweit **stummschalten**, und Hosts bestimmen alle Regeln ihrer
  Welt.
- **Es gibt keine Join- oder Freundes-Codes:** Gruppen (Crews) entstehen nur, indem man einen Spieler
  einlädt, der in diesem Moment in derselben Welt online ist.

**Die sicherste Variante für jüngere Kinder** ist die eigene private Welt: auf dem eigenen Rechner
hosten (LAN) — das Spiel bringt alles mit. Siehe [SELF_HOSTING](../developer/SELF_HOSTING.md), oder
einfach Einzelspieler spielen. Eine private Familienwelt hat genau die Spieler, die Sie eingeladen
haben, und Sie halten jeden Schalter (Roboter, Banditen und andere Gegner, Sprache, Chatfilter, Besucher).
Unter Windows öffnet der Einzelspieler nichts zum Netzwerk. Eine Welt für andere Rechner zu hosten
braucht einmalig eine Firewall-Freigabe von einem Administrator-Konto; das Spiel fragt vor dem Start der
Welt danach und sagt das in einfachen Worten, sodass ein Kind einen Erwachsenen holt, statt sich durch
einen Systemdialog zu klicken.

## Daten

- **Konten sind bewusst pseudonym.** Nirgends wird nach E-Mail, echtem Namen oder Geburtsdatum gefragt.
  Ein Spielername ist alles.
- Das optionale Welten-Portal speichert diesen Spielernamen und technische Sitzungsdaten für gehostete
  Welten; Fehlerberichte (F1/F2) enthalten den getippten Text plus technische Logs und werden von den
  Entwicklern gelesen.
- Es gibt **kein Analyse-/Tracking-SDK und kein Werbenetzwerk** im Spiel.
- **Startzählung ohne Kennung.** Beim Start lädt das Spiel seine Seite „Was ist neu?“ von unserem Server und
  nennt dabei Spielversion und Plattform. Wir zählen daraus nur, wie oft das Spiel pro Tag, Version und Plattform
  gestartet wurde – ohne IP-Adresse, ohne Kennung, ohne Verknüpfung mit anderen Daten. Ein Neustart direkt nach
  einem Update im Spiel zählt gesondert, nicht als neuer Start. Ist unser Server nicht erreichbar, kommen die
  Neuigkeiten von GitHub. Einzelheiten stehen in der Datenschutzerklärung des Portals.
- **Spielzeit ohne Kennung, abschaltbar.** Beim Beenden meldet das Spiel, wie lange es lief, mit Spielversion und
  Plattform; im Browser meldet es das auch während des Spielens und beim Verlassen des Tabs, jeweils mit der bisherigen
  Dauer (eine spätere Meldung ersetzt die frühere), und eine Pause von mehr als 30 Minuten im Hintergrund beendet die
  Sitzung. Kommt eine Meldung nicht an, geht die Dauer beim nächsten Start mit.
  Gespeichert werden nur Zählungen pro Tag, Version, Plattform und Dauerbereich – ohne IP-Adresse, ohne Kennung.
  Abschalten: Einstellungen → „Spielzeit anonym übermitteln“.
- **Texturen einreichen.** Kinder können im Spiel selbst gemalte 64×64-Texturen an die Entwickler schicken.
  Dabei wird kein echter Name, keine E-Mail und kein Standort abgefragt – der Dialog fragt nach einem
  *Spitznamen* und bittet ausdrücklich, nicht den echten Namen zu nehmen; das Kind bestätigt, dass es das Bild
  selbst gemalt hat, dass die Entwickler es im Spiel verwenden dürfen und dass es mindestens 16 ist **oder die
  Eltern einverstanden sind**. Jede Einreichung wird von uns von Hand geprüft, bevor irgendetwas ins Spiel
  kommt; was wir nicht übernehmen, löschen wir spätestens nach zwölf Monaten. Wenn Sie nicht möchten, dass
  eine Einreichung verwendet wird, schreiben Sie uns – wir löschen sie, und eine bereits veröffentlichte
  Textur entfernen wir mit der nächsten Version.
- **Schiffe, Stationen, Städte, Skins und HUD-Rahmen einreichen.** Schiffs-, Stations- und Stadt-Editor sowie der
  Charakter-Editor (Avatar-Designer im Menü, *Aussehen* in einer Welt – Skins und selbst gemalte HUD-Rahmen) haben
  denselben *Einreichen*-Knopf mit demselben Dialog: Spitzname statt echtem Namen (oder
  keiner), eine freiwillige Notiz und dieselben drei Bestätigungen. Gesendet werden: das Werk selbst, ein Bild
  davon, sein Name und **alle Texte darin** (z. B. die Beschreibung eines Schiffs oder Beschriftungen von Schildern
  und Geräten), der Spitzname, die Notiz, die Spielversion und eine anonyme Kennung, über die wir im Spiel antworten
  können – keine E-Mail, kein echter Name, kein Standort. Ein Mensch liest jede Einreichung samt all dieser Texte,
  bevor irgendetwas ins Spiel kommt; Namen werden nie automatisch übernommen. Was wir nicht übernehmen, löschen wir
  spätestens nach zwölf Monaten; für Löschwünsche gilt dasselbe wie bei Texturen.
- **Texturen anderer Spieler.** In einer Mehrspieler-Welt können deren Administratoren Texturen für alle
  dort ersetzen. *Tab-Menü → Charakter → Texturen dieser Welt anzeigen → Aus* schaltet das für das Spiel Ihres
  Kindes ab, in jeder Welt.
- **KI-formulierte Sätze von Spielfiguren.** Auf den offiziellen gehosteten Welten formuliert ein Sprachmodell
  (OVHcloud AI Endpoints, EU) manche kurzen Sätze der Spielfiguren — Begrüßungen von Siedlern, Bemerkungen der
  Schiffs-KI VEGA, Begleittexte am Auftragsbrett. Dorthin geht der Spielkontext des Moments: welche Figur spricht, ihr
  Beruf, der Ort und die Situation (die Datenschutzerklärung des Portals führt das auf). **Chat-Nachrichten werden nie
  übermittelt**, und ein Gespräch mit einer Figur heißt Antworten auswählen, nicht frei tippen. Für jeden Satz gibt es
  einen geschriebenen Ersatz, das Spiel funktioniert ohne KI genauso. Der Einzelspieler nutzt sie nicht, und jeder Host
  entscheidet für seine eigene Welt (`BBS_AI_LEVEL=Off` schaltet sie ab).

## Zeit, Geld, Fairness

- Keine Energie-Timer, keine Täglich-einloggen-Mechaniken, kein Bezahlen für Fortschritt — das Spiel
  nutzt keine Bindungstricks. Der Fortschritt wird lokal (oder auf dem Server der Welt) gespeichert und
  wartet.
- **Eine Pausen-Erinnerung ist voreingestellt.** Nach 60 Minuten Spielzeit schlägt die Schiffs-KI VEGA eine Pause vor
  („Denk dran — es gibt auch noch die echte Welt") und wiederholt das in jedem weiteren Abstand, jedes Mal
  nachdrücklicher („Immer noch unterwegs? Die Sterne laufen nicht weg."). *Einstellungen → Spiel → Spielzeit →
  Pausen-Erinnerung* schaltet sie ab oder stellt den Abstand ein (15 bis 240 Minuten).
- Der Adventskalender (Dezember) folgt derselben Regel: Jeden Tag geht ein neues Türchen auf, aber
  verpasste Türchen warten einfach bis zum 6. Januar — keine Serie, kein Bonus fürs tägliche
  Wiederkommen, nichts geht verloren, wenn man Tage auslässt. Die Materialien darin sind eine kostenlose
  Überraschung (nichts wird gekauft, nichts wird eingesetzt).
- Mehrspieler ist standardmäßig kooperativ. Verbündete können einander nicht schaden — selbst auf
  Servern, deren Host Kampf zwischen Spielern erlaubt hat.

## Fragen oder Sorgen

Eröffnen Sie ein Issue auf [GitHub](https://github.com/marceld23/BlocksBeyondTheStars/issues) oder
nutzen Sie die Feedback-Taste im Spiel (**F1**, Browser **F2**) — beides landet bei den Entwicklern
(einem Vater, der das Spiel mit den eigenen Kindern spielt). Meldungen wie „mein Kind hat etwas
Unangemessenes gesehen" nehmen wir ernst und handeln.
