# Datenschutzerklärung / Privacy Policy – AVA Racing Companion

*Stand / Last updated: 2026-11-30*

---

## Deutsch

### 1. Verantwortlicher
**Martin Fleth-Jagielski** (AVA Racing Team)  
Quellcode & Kontakt: https://github.com/jagge1988/ava-racing-companion

### 2. Welche Daten verarbeitet die App?
**AVA Racing Companion** ist eine quelloffene Companion-App für iRacing. Sie liest ausschließlich lokal und **nur lesend** Telemetrie- und Session-Daten aus dem laufenden iRacing-Client sowie optional aus lokalen `.ibt`-Telemetriedateien (`Documents\iRacing\telemetry`).

Folgende Daten werden – **erst nach ausdrücklicher Kopplung** über `/pair` im AVA Racing Discord-Bot – an unseren selbst betriebenen Team-Server übertragen:
- **Session- & Runden-Metadaten:** SubSession-ID, Strecke, Fahrzeug, Rundenzeiten, Spritverbrauch, Reifensatz und Reifenverschleiß, Boxenstopp-Zeiten sowie (in Rennsessions) Reifensätze und Boxenstopps der Teilnehmer im jeweiligen Rennen.
- **60-Hz-Telemetrie-Traces (optional abschaltbar):** Geschwindigkeit, Pedal- & Lenkeingaben, Gang, Drehzahl, Streckenposition (`Lat`/`Lon`/`LapDist`), Schwimmwinkel sowie Assistenz-Flags (ABS/DRS/ERS).
- **Geräte-Kopplung:** Beim Koppeln wird dein Gerätename (`MachineName`) an den Bot übermittelt; das persönliche Zugangs-Token wird lokal über **Windows DPAPI** benutzergebunden verschlüsselt gespeichert.

### 3. Was die App ausdrücklich NICHT tut
- Keine Werbung, kein Tracking, keine Analytics-SDKs.
- Keine Weitergabe von Daten an Dritte.
- Keine persönlichen Uploads im Spectator-/Replay-Modus oder bei abweichendem iRacing-Account.
- Keine Netzwerk-Uploads während aktiver Fahrt (`IsOnTrack`).

### 4. Widerruf & Löschung
- Du kannst die Kopplung jederzeit in der App über **„Trennen“** oder in Discord über **`/unpair`** widerrufen.
- Lokale Einstellungen, Logs und das verschlüsselte Token liegen unter `%APPDATA%\AvaRacingCompanion\` und können jederzeit gelöscht werden.
- Zur Löschung bereits übertragener Telemetriedaten auf dem Team-Bot wende dich an die Teamleitung bzw. über GitHub Issues.

---

## English

### 1. Controller / Developer
**Martin Fleth-Jagielski** (AVA Racing Team)  
Source code & contact: https://github.com/jagge1988/ava-racing-companion

### 2. Data Processed by the App
**AVA Racing Companion** is an open-source companion app for iRacing. It reads local iRacing shared-memory telemetry and optionally local `.ibt` telemetry files (`Documents\iRacing\telemetry`) strictly in **read-only** mode.

Only **after explicit pairing** via `/pair` in the AVA Racing Discord bot, the following data is transmitted over HTTPS to our self-hosted team bot server:
- **Session & lap data:** SubSession ID, track, car, lap times, fuel usage, tire compound and wear, pitstop durations, and (in race sessions) field tire compounds and pitstops.
- **60-Hz telemetry traces (optional, toggleable):** Speed, pedal and steering inputs, gear, RPM, track coordinates (`Lat`/`Lon`/`LapDist`), computed slip angle, and assist flags (ABS/DRS/ERS).
- **Device pairing:** Your Windows machine name is sent during pairing; the personal access token is stored locally encrypted via **Windows DPAPI** (`CurrentUser` scope).

### 3. What the App Does NOT Do
- No advertising, no analytics, no third-party tracking SDKs.
- No sale or sharing of data with third parties.
- No personal telemetry uploads during spectator/replay mode or when a different iRacing account is logged in.
- No network uploads while actively driving on track (`IsOnTrack`).

### 4. Revocation & Deletion
- You can revoke access at any time by clicking **Unpair (Trennen)** in the app or running **`/unpair`** in Discord.
- Local settings, logs, and the encrypted token are stored in `%APPDATA%\AvaRacingCompanion\` and can be deleted at any time.
- To request deletion of previously uploaded telemetry data on the team server, please contact the team admins or open an issue on GitHub.
