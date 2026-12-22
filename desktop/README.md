# NexusCraft Desktop 1.0

Windows-Oberfläche für einen lokal installierten [Prism Launcher](https://prismlauncher.org/).
Benötigt Windows und .NET Framework 4.8. Minecraft Java muss im Microsoft-Konto verfügbar sein.

1. Prism aus der offiziellen Quelle installieren. NexusCraft.exe öffnen. Bei Bedarf Prism-EXE und Datenordner in NexusCraft auswählen.
2. In Prism das Microsoft-Konto hinzufügen. NexusCraft zeigt aus der lokalen accounts.json nur den Spielernamen und berücksichtigt nur MSA-Konten mit canPlayMinecraft. Dies ist ein Hinweis auf die gespeicherte Berechtigung, kein Ersatz für die Authentifizierung: Prism prüft das Konto selbst.
3. In Prism eine Minecraft-Instanz erstellen oder importieren. NexusCraft aktualisieren, ein Konto und eine Instanz wählen, Minecraft starten.

NexusCraft ruft Prism direkt mit den dokumentierten Argumenten auf: `--dir ... --launch ... --profile ...`. Es speichert keine Passwörter oder Anmeldetoken; die Anmeldung und Minecraft-Downloads übernimmt Prism. Die EXE ist nicht digital signiert. Der Quellcode ist öffentlich.

Die App liest den Standard-Instanzordner oder den in prismLauncher.cfg konfigurierten InstanceDir. Zusätzliche Instanzverzeichnisse werden derzeit nicht automatisch zusammengeführt. Bei einem individuellen Prism-Datenordner kann dieser explizit gewählt werden.

Die Web-App bleibt ein separater Katalog. Exportierte Web-Pläne können in den Desktop-Tab importiert werden, werden jedoch nicht automatisch installiert. Name, Version und Loader werden gespeichert; eine passende installierte Instanz kann ausgewählt werden.

## Build
C# / .NET Framework 4.8, no third-party dependencies. Use a developer command prompt with .NET Framework 4.8 references installed:
```
csc /nologo /target:winexe /platform:anycpu /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Runtime.Serialization.dll /r:System.Xml.dll /out:NexusCraft.exe NexusCraft.cs
```

## Verification
Fixture tests passed for account filtering, custom instance directory, Fabric metadata, shell-free launch arguments, rejecting offline/missing instances, Windows argument escaping, web-plan import. Actual Windows GUI and Minecraft launch require a Windows PC with Prism and a Minecraft account; not tested in the Linux build environment.
