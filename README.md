# ASTRIX

Organisateur de bureau Windows 10/11 — range applications, dossiers, images et jeux dans des **cases**, avec une interface sombre blanc/bleu.

## Fonctionnalités V1

- Cases déplaçables / redimensionnables épinglées au bureau
- Onglets, roll-up, verrouillage, mode Ghost
- Portails dossiers (Bureau, Téléchargements, custom) + mise à jour live
- Auto-organisation par règles (`*.exe`, `*.png`, …)
- Multi-moniteurs, hotkeys globaux, icône tray
- Thèmes Neon Blue / Ice White / Obsidian
- Paramètres : Général, Apparence, Règles, Raccourcis, À propos
- Auto-update via GitHub Releases (`ASTRIX-Setup-*.exe`)
- Installateur self-contained win-x64

## Prérequis (développement)

- Windows 10/11 x64
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) (pour l’installateur)

## Lancer en développement

```powershell
dotnet run --project src/Astrix.App -c Release
```

## Tests

```powershell
dotnet test -c Release
```

## Publier + installateur

```powershell
dotnet publish src/Astrix.App/Astrix.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o publish/win-x64

& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\AstrixSetup.iss
```

Le setup est généré dans `installer/Output/ASTRIX-Setup-1.1.0.exe`.

## Publier une mise à jour

1. Monte la version dans `src/Astrix.App/Astrix.App.csproj` et `installer/AstrixSetup.iss`.
2. Rebuild + Inno Setup (commandes ci-dessus).
3. Crée une **GitHub Release** taguée `vX.Y.Z` et joins `ASTRIX-Setup-X.Y.Z.exe`.
4. Dépôt privé : dans ASTRIX → **À propos**, colle un PAT GitHub (scope `repo`).

Au démarrage (ou via le tray), ASTRIX propose le téléchargement et lance l’installateur.

## Utilisation rapide

1. Installe puis lance **ASTRIX** (icône dans la zone de notification).
2. Clic droit tray → **Paramètres** ou **Nouvelle case**.
3. **Auto-organiser** pour classer le Bureau via les règles.
4. Menu ☰ d’une case : portail dossier, Ghost, verrouillage, édition visuelle.
5. Hotkeys par défaut :
   - `Ctrl+Alt+N` nouvelle case
   - `Ctrl+Alt+H` afficher / masquer
   - `Ctrl+Alt+T` auto-organiser
   - `Ctrl+Alt+S` paramètres

Configuration persistée dans `%AppData%\ASTRIX\settings.json`.

## Structure

```
src/Astrix.App      Application WPF + tray + hotkeys
src/Astrix.Core     Modèles, règles, SettingsStore
src/Astrix.Shell    Win32 desktop / Shell icons
src/Astrix.UI       Cases, thèmes, paramètres
installer/          Script Inno Setup
assets/             Logo & icône
```

## Licence

MIT — voir [LICENSE](LICENSE).
