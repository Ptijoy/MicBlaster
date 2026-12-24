# MicBlaster

[English](README.md) · **Français**

*by Ptijoy*

Sature volontairement le son du micro. Deux versions :

- `MicBlaster.cs` : application Windows, avec retour son et mode « EXTRÊME » (graves et son cassé).
- `micblaster.html` : page web à ouvrir dans un navigateur.

## Envoyer le son dans Discord ou un jeu

L'application ne crée pas de micro. Il faut un périphérique audio virtuel : **Voicemeeter** ou **VB-CABLE**
(gratuits, de VB-Audio : https://vb-audio.com). Redémarrez le PC après l'installation.

### Avec Voicemeeter

1. Ouvrez Voicemeeter et laissez-le ouvert.
2. Dans MicBlaster : « Micro » = votre vrai micro, « Sortie » = **Voicemeeter Input**.
3. Dans Voicemeeter, sur la tranche « Virtual Input », activez **B** (ou **B1**).
4. Dans Discord ou le jeu : micro = **Voicemeeter Output** (ou **Voicemeeter Out B1**).

### Avec VB-CABLE

1. Dans MicBlaster : « Sortie » = **CABLE Input**.
2. Dans Discord ou le jeu : micro = **CABLE Output**.

Dans Discord, désactivez la suppression de bruit et le contrôle automatique du gain, sinon l'effet est atténué.

Attention au volume, surtout au casque.

## Compilation de la version Windows

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /codepage:65001 /target:winexe /optimize /out:MicBlaster.exe MicBlaster.cs
```

## Télécharger

Va dans [Releases](https://github.com/Ptijoy/MicBlaster/releases) et prends `MicBlaster.exe` (sans installation) ou `MicBlaster.msi` (installateur).

## Pas de signature : l'avertissement est normal

Les `.exe` et `.msi` de ce projet **ne sont pas signés** (un certificat de signature est payant).
Windows SmartScreen peut afficher « Windows a protégé votre ordinateur », et certains antivirus
peuvent signaler un programme non signé et peu téléchargé (faux positif).

- SmartScreen : **Informations complémentaires → Exécuter quand même**.
- Télécharge uniquement depuis la page [Releases](https://github.com/Ptijoy/MicBlaster/releases) de ce dépôt.
- Pour vérifier un fichier, compare son empreinte : `Get-FileHash .\MicBlaster.exe -Algorithm SHA256`
- En cas de doute, ne désactive pas ton antivirus : compile toi-même depuis le code source.
