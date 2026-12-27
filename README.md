# Aftermath of Conflict 0.4.0 — candidat Meitou 0.53.0

Anciennement Dynamic Battlefields. Mod de traces narratives très locales, et non de simulation des guerres. Les affrontements déjà traités par le moteur peuvent laisser un repère temporaire et un petit abri abandonné. Le suivi des affrontements PNJ est configurable. Le nombre de campements est plafonné à huit et deux camps du mod sont espacés d'au moins 700 unités monde. Les débris disparaissent progressivement. Le butin est désormais désactivé par défaut pour éviter les doublons économiques; il reste explicitement optionnel. Désactiver les abris empêche les nouveaux camps, les camps existants expirent normalement. Les combats hors des régions chargées ne sont pas simulés. Aucun fonctionnement de Dustlife n'est remplacé; sa coexistence réelle n'est pas encore testée. Les traces visuelles n'ajoutent pas de comportement de combat.

## État

- Source 0.3.0 récupérée de la sauvegarde WIM, ancienne archive intacte.
- DLL candidate 0.4.0 et son vérificateur historique compilés contre les références officielles 0.53.0 (.NET SDK 11.0.100), 0 erreur / 0 avertissement chacun. Le vérificateur historique 0.25 n'a pas été exécuté et conserve ses assertions d'ancien comportement.
- 8 tests purs réussis : trois options par défaut, seuil et symétrie de l'espacement, lecture d'un ancien enregistrement JSON, identité historique du tag d'objet, sérialisation aller-retour.
- Pas de test rendu, carte, partie ni transition d'une sauvegarde réelle en 0.53.0. Ne pas publier comme validé dans le jeu.
- ID technique `kenshiprojects.dynamic-battlefields`, nom du fichier .mod, point d'entrée, schéma et tags historiques conservés. Une seule version du mod à la fois. Nom public souhaité : Aftermath of Conflict.
- Anciennes preuves 0.25 : source et archive d'origine. Essais de jeu 0.53 à prévoir : anglais et français, actualisation repère, camps proches, expiration, carte et compatibilité Dustlife/TWR.