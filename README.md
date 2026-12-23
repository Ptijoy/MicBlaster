# Micro saturé

*by Ptijoy*

Sature volontairement le son du micro. Deux versions :

- `MicroSature.cs` : application Windows, avec retour son et mode « EXTRÊME » (graves et son cassé).
- `micro-sature.html` : page web à ouvrir dans un navigateur.

Pour envoyer le son dans Discord, choisissez « CABLE Input » comme sortie (nécessite un câble audio virtuel).

Attention au volume, surtout au casque.

## Compilation de la version Windows

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /codepage:65001 /target:winexe /optimize /out:MicroSature.exe MicroSature.cs
```
