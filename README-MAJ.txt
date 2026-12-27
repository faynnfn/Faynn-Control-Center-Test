Faynn Control Center v44 - GitHub updater
Depot : https://github.com/faynnfn/Faynn-Control-Center
Publication : compiler ControlCenter en win-x64, archiver le contenu du dossier publish (ControlCenter.exe a la racine) sous FaynnControlCenter-win-x64.zip, calculer son SHA-256 et publier un asset texte FaynnControlCenter-win-x64.zip.sha256 contenant les 64 caracteres hexadecimaux. Tag de Release : v44.0.0 (ou superieur).
Le programme v43.0.0 interroge /releases/latest et compare les versions. Une nouvelle version ne sera proposee que lorsqu'une Release plus recente et ses deux assets existeront.
Updater : telecharge et verifie SHA256, quitte le programme, extrait le zip et remplace les fichiers avec sauvegarde temporaire, puis relance ControlCenter.exe. L'application doit etre dans un dossier inscriptible par l'utilisateur.
Limites : publication sur GitHub non realisee; aucun exe Windows compile ici; aucun test de mise a jour reel sur Windows. Ne pas distribuer des releases non fiables.
