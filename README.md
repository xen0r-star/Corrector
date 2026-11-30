# Corrector

Petit utilitaire Windows qui corrige l'orthographe et la grammaire **de n'importe quel texte sélectionné**, en local, grâce à [Ollama](https://ollama.com). Aucune donnée ne quitte ton ordinateur.

1. Sélectionne du texte dans n'importe quelle application.
2. Appuie sur le raccourci (par défaut **Ctrl + Maj + Espace**).
3. Le texte est remplacé par sa version corrigée.

## Démarrage rapide

**Option A : exécutable**
Télécharge `Corrector.exe` (voir *Publier* plus bas pour le générer) et lance-le.

**Option B : depuis le code**
Prérequis : [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```
git clone <ton-repo>
cd Corrector
dotnet run
```

Au premier lancement, la fenêtre de paramètres s'ouvre sur la page **Ollama et modèle** :

- si Ollama n'est pas installé → bouton **Installer Ollama** (téléchargement de l'installeur officiel, sans droits administrateur) ;
- si Ollama est installé mais arrêté → bouton **Démarrer Ollama** (ou démarrage automatique) ;
- si le modèle n'est pas là → bouton **Télécharger** (par défaut `qwen2.5:3b`).

## Utilisation

- **Clic gauche** sur l'icône de la zone de notification : ouvre les paramètres.
- **Clic droit** : petit menu (Ouvrir / Quitter).
- Les réglages sont **enregistrés instantanément**.

### Paramètres

| Page | Réglage |
|---|---|
| Général | Raccourci clavier, lancement avec Windows, lancement automatique d'Ollama |
| Ollama et modèle | État d'Ollama (installer / démarrer), URL du serveur, choix du modèle, téléchargement d'un modèle, durée de maintien en mémoire (*keep alive*), température, longueur maximale |
| Invite système | Le *prompt* envoyé au modèle avant chaque texte (avec bouton de réinitialisation) |

Les réglages sont stockés dans `%APPDATA%\Corrector\settings.json`.

## Publier un .exe

```
publish.bat          # léger : un seul .exe (~quelques centaines de Ko), demande le .NET 8 Desktop Runtime
publish.bat full     # autonome : un seul .exe, aucun prérequis (plus volumineux)
```

Le résultat est dans `dist\Corrector.exe`.

## Structure du projet

```
Corrector/
├─ Corrector.csproj
├─ Program.cs                  Point d'entrée (instance unique)
├─ publish.bat                 Génère l'exécutable
├─ App/
│  └─ TrayApp.cs               Icône de notification, démarrage, orchestration
├─ Core/
│  ├─ AppSettings.cs           Réglages (JSON) + valeurs par défaut
│  ├─ AutoStart.cs             Lancement avec Windows (registre HKCU\...\Run)
│  ├─ CorrectionService.cs     Copier → corriger → coller
│  ├─ ClipboardHelper.cs       Presse-papier (sauvegarde / restauration)
│  └─ HotkeyFormat.cs          Affichage du raccourci
├─ Ollama/
│  ├─ OllamaClient.cs          API HTTP : chat, modèles, téléchargement
│  └─ OllamaManager.cs         Détection, installation, démarrage d'Ollama
├─ Native/
│  ├─ NativeMethods.cs         Appels Win32 (raccourci, SendInput, DWM…)
│  └─ HotkeyWindow.cs          Fenêtre invisible qui reçoit le raccourci global
└─ UI/
   ├─ SettingsWindow.cs        Fenêtre de paramètres (style PowerToys)
   ├─ ToastForm.cs             Petite bulle « Correction en cours… »
   ├─ Theme.cs                 Couleurs clair/sombre
   ├─ AppIcon.cs               Icône dessinée par le code
   └─ Controls/                ToggleSwitch, SettingCard, CardPage, NavButton, ProgressStrip
```

## Dépannage

- **« Le raccourci est déjà utilisé »** : change-le dans *Général*.
- **« Ollama injoignable »** : vérifie l'URL dans *Ollama et modèle* et active *Lancer Ollama automatiquement*.
- **« Modèle introuvable »** : télécharge-le depuis *Ollama et modèle*.
