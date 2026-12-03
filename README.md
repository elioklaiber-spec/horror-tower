# Horror Tower

Jeu d'horreur à la première personne réalisé avec **Unity 6** (URP).
Vous êtes au rez-de-chaussée d'un immeuble abandonné de 10 étages (100 m × 100 m par étage).
Trouvez l'escalier de chaque étage, montez jusqu'au toit et fuyez en hélicoptère… sans vous faire attraper.

Tout le contenu (immeuble, monstres, textures, sons, image du menu) est **généré par le code** :
le dépôt ne contient aucun modèle 3D, texture ou son externe.

## Télécharger et jouer

1. Allez dans l'onglet **[Releases](../../releases)** et téléchargez le dernier `HorrorTower.zip`.
2. Décompressez-le (clic droit → *Extraire tout*) puis lancez `HorrorTower.exe`.
3. Si Windows affiche « Windows a protégé votre ordinateur » : *Informations complémentaires* → *Exécuter quand même*
   (le jeu n'est pas signé numériquement).

Configuration : Windows 10/11 64 bits, carte graphique compatible DirectX 11.

## Contenu du jeu

- **Immeuble généré aléatoirement** à chaque partie : chaque étage est un labyrinthe de 100 pièces,
  l'escalier est placé au hasard (panneau vert lumineux), hélicoptère sur le toit.
- **Obscurité totale** : on ne voit que ce qu'éclaire la lampe… et les yeux des monstres.
- **Lampe de poche capricieuse** : elle grésille, clignote, s'éteint… et se rallume sur un screamer
  (4 screamers différents).
- **Pistolet** avec lampe tactique, 8 balles par chargeur, munitions à ramasser. Une balle dans la tête suffit souvent.
- **Concentration (clic droit)** : ralenti et visée précise pendant 10 s, recharge en 20 s.
- **5 espèces de monstres**, une par étage : Rôdeurs, Rampants, Géants, Aveugles (ils vous entendent),
  Spectres (ils se téléportent). Versions « mutées » dans les étages supérieurs.
- **Ambiance** : sons 3D (grincements, chuchotements, coups, cris lointains), retours de courant
  où tous les néons clignotent puis s'éteignent, éclairs dans le menu.
- **Mini-carte**, 6 **tenues** (civil, agent de sécurité, pompier, militaire, ouvrier, médecin).
- **Mode en ligne de 2 à 4 joueurs** (voir plus bas).

## Commandes

| Touche | Action |
|---|---|
| ZQSD / WASD | Se déplacer |
| Maj | Courir (endurance limitée) |
| Souris | Regarder |
| Molette | Lampe ↔ pistolet |
| Clic gauche | Tirer |
| Clic droit | Concentration (ralenti + visée) |
| R | Recharger |
| E | Monter dans l'hélicoptère |
| Échap | Pause |

## Mode en ligne

Menu → **Jouer en ligne** → pseudo + tenue → **Rechercher une partie**.
Dès que 2 joueurs sont réunis, la partie démarre 10 secondes plus tard (2, 3 ou 4 joueurs).

- Pas de serveur à louer : un des joueurs héberge la partie et **Unity Relay** relie les autres par Internet
  (aucun port à ouvrir). La recherche de partie utilise **Unity Lobby**.
- Si les services Unity sont injoignables, le jeu cherche automatiquement une partie en **réseau local**.
- Les coupures de lampe, screamers et retours de courant arrivent à des moments différents pour chaque joueur.
- Plus on est nombreux, plus les monstres sont nombreux, rapides et résistants.
- Pseudos au-dessus des têtes, un point de couleur par joueur sur la mini-carte.

## Compiler le projet

1. Installez **Unity 6000.3.28f1** (Unity 6.3 LTS) via Unity Hub.
2. Ouvrez ce dossier comme projet Unity (la première ouverture recrée le dossier `Library`).
3. Menu **Horror Tower → Créer la scène de jeu** si la scène `Assets/HorrorTower/HorrorTower.unity` manque,
   puis **Play**, ou **Horror Tower → Construire le jeu (Windows)** pour produire l'exécutable dans `../Jeu/`.

Paquets utilisés : Universal Render Pipeline, Input System, Netcode for GameObjects, Unity Transport,
Multiplayer Services (Lobby + Relay).

> **Mode en ligne et forks** : le projet est lié au projet Unity Cloud de l'auteur
> (`ProjectSettings/ProjectSettings.asset`, champ `cloudProjectId`). Si vous publiez votre propre version,
> liez-la à **votre** projet Unity Cloud (*Edit → Project Settings → Services*) et activez Relay et Lobby.

## Organisation du code

| Fichier | Rôle |
|---|---|
| `HorrorGame.cs` | Point d'entrée, menus, interface, screamers, état de la partie |
| `Tower.cs` / `TowerBuilder.cs` / `GeometryBuilder.cs` | Génération des étages, escaliers, décor |
| `PlayerController.cs` / `Beam.cs` | Joueur, lampe, pistolet, concentration |
| `Monster.cs` | Les 5 espèces, IA, animation procédurale |
| `NetSession.cs` / `RemotePlayer.cs` | Mode en ligne (Lobby, Relay, réseau local) |
| `ProcTex.cs` / `ProcAudio.cs` / `AmbientSounds.cs` | Textures et sons générés par le code |
| `Skins.cs`, `Minimap.cs`, `MenuArt.cs`, `PowerSurge.cs`, `Helicopter.cs` | Tenues, carte, menu, coupures de courant, fin |
