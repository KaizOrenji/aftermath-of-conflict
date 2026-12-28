# Aftermath of Conflict 0.4.2 — candidat Meitou 0.27.0

Anciennement Dynamic Battlefields. Mod de traces narratives très locales, et non de simulation des guerres. Les affrontements déjà traités par le moteur peuvent laisser un repère temporaire et un petit abri abandonné. Le suivi des affrontements PNJ est configurable. Le nombre de campements est plafonné à huit et deux camps du mod sont espacés d'au moins 700 unités monde. Les débris disparaissent progressivement. Le butin est désormais désactivé par défaut pour éviter les doublons économiques; il reste explicitement optionnel. Désactiver les abris empêche les nouveaux camps, les camps existants expirent normalement. Les combats hors des régions chargées ne sont pas simulés. Aucun fonctionnement de Dustlife n'est remplacé; sa coexistence réelle n'est pas encore testée. Les traces visuelles n'ajoutent pas de comportement de combat.

## État

- Source 0.3.0 récupérée de la sauvegarde WIM, ancienne archive intacte.
- DLL candidate 0.4.1 et son vérificateur historique compilés contre les références officielles 0.53.0 (.NET SDK 11.0.100), 0 erreur / 0 avertissement chacun. Le vérificateur historique 0.25 n'a pas été exécuté et conserve ses assertions d'ancien comportement.
- 8 tests purs réussis : trois options par défaut, seuil et symétrie de l'espacement, lecture d'un ancien enregistrement JSON, identité historique du tag d'objet, sérialisation aller-retour.
- Pas de test rendu, carte, partie ni transition d'une sauvegarde réelle en 0.53.0. Ne pas publier comme validé dans le jeu.
- ID technique `kenshiprojects.dynamic-battlefields`, nom du fichier .mod, point d'entrée, schéma et tags historiques conservés. Une seule version du mod à la fois. Nom public souhaité : Aftermath of Conflict.
- Anciennes preuves 0.25 : source et archive d'origine. Essais de jeu 0.53 à prévoir : anglais et français, actualisation repère, camps proches, expiration, carte et compatibilité Dustlife/TWR.
Validation complémentaire : 28 contrôles moteur managé officiel 0.53.0 réussis en anglais et français, avec données vanilla en lecture seule et sauvegardes synthétiques isolées. Les marqueurs locaux et nom français, exclusion des doublons, camp temporaire, absence de butin par défaut, rechargement et expiration, ainsi que deux incidents voisins conservant deux marqueurs mais un seul camp sont vérifiés. Aucun client graphique, GPU, parcours terrain réel ou test de compatibilité inter-mods ; l'option de butin réactivée n'est pas revalidée en 0.53.0.

V0.4.1 : l'ancienne version laissait Meitou remplacer un payload JSON illisible par une liste vide au prochain enregistrement. Maintenant, le contenu interne invalide est conservé octet pour octet et le système désactivé pour ce monde. Aucun nettoyage automatique d'un état corrompu ; une enveloppe Meitou invalide elle-même reste une limitation du moteur. 30 contrôles managés EN et 30 FR (dont deux nouveaux pour la corruption), huit tests purs et quatre compilations propres réussis. Une sauvegarde de joueur n'a pas été chargée.

## Meitou 0.27 compatibility candidate 0.4.2
Version distincte : cible exacte 0.27.0/API 2. Source C# de production inchangée, manifeste adapté, tests synthétiques sur les DLL exactes installées : 30/30 EN et 30/30 FR (traces locales, seuil/deduplication/caps, expiration, état corrompu). Aucun jeu graphique, GPU ni sauvegarde utilisateur. La version 0.53 historique reste distincte.
