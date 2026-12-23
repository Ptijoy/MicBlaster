# MicBlaster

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
