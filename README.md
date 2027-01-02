# Bumpolino

A cute arcade racing game in a toy world. Up to eight Vehicles race on compact Tracks, seen from above at a slight angle. They bump each other, their Drivers swear, and whoever crashes too hard flies out through the windscreen, runs back and climbs in again.

![Eight Vehicles right after the start on the race circuit](docs/images/race.jpg)

## What is in it

- **Seven Tracks:** race circuit, city, desert, beach, mountains, forest and pirate harbour, with bridges, tunnels, jumps, puddles and moving Obstacles. In the pirate harbour a fort fires cannonballs at the road and a kraken swings its arm across it. Drive them one at a time or as a Cup.
- **Derby instead of a Race:** three minutes in an enclosed Arena, in which Bumps and Crashes give points, alone, together or as a Cup in both Arenas. One is a scrapyard with a hill to jump over and a crane that swings a wreck through it. The other is a bumper car rink in the middle of a funfair, among spectators who cheer at every Bump.
- **Autoball:** two Teams with up to two Vehicles each, a big Ball and two Goals in a stadium. Whoever has more Goals after three minutes wins, and after a draw the next Goal does. The stands are full of spectators in the colours of both Teams, and every Goal is celebrated with a horn and confetti. Everybody chooses their Team, and Bots fill it up.
- **Knockout:** the last one of every lap is out and leaves with an ejector seat, until only one is left. A sign shows who has to hurry. Players who are out go on in a Balloon and drop tomatoes on the others.
- **Weather:** sun, rain, a moonlit night or left to chance. Rain makes everything slippery and leaves more puddles. Only the rink of the bumper cars always stays dry. At night, headlights, street lamps, floodlights, lit windows and campfires shine, and everything drives as in the sun.
- **Eight Vehicle Models:** buggy, mini, pickup, sports car, Bumper Car, tractor, ice cream van and fire engine, which differ in shape and handling.
- **Ten Power-Ups:** Turbo, Oil Slick, Shield, Giant Car, Jump Spring, Boxing Glove, Magnet, Bee Swarm, Scare Horn and Swap.
- **Awards:** after a Race, a Derby, a Knockout, Autoball or a Cup every Player gets a funny title, from Battering Ram to Clean Driver, so that whoever came last has something to laugh about too.
- **Highlights:** at the end of every contest the best moments are shown again in slow motion and from close by: the Goals, the last ejector seat or the most violent Crashes. Anyone can skip them, on their own PC only, and the Preferences switch them off.
- **Preferences** on a page of their own: music, sounds, language, resolution, Graphics Quality, screen shake, rumble and Highlights. They apply to one PC only. All but the language can be changed in the Lobby of a network game too.
- **Graphics Quality** High, Medium or Low. On Low the game also runs smoothly on a PC without a graphics card of its own.
- **Refuelling:** whoever runs out of fuel can only crawl to the Pit Lane. It can be switched off.
- **Up to four Players on one PC,** with a shared picture, or a split screen for two. Whoever plays alone on a PC can also follow their Vehicle from behind in a Race or a Knockout.
- **Up to eight Vehicles in a network game** of several PCs, on the LAN or over the internet.
- **Bots** that fill the free places, in three strengths or mixed, with names such as Mildred and Archibald.
- **Colours and symbols** that tell the Vehicles apart, also for people who can't distinguish all colours.
- **Help in the menu** with the controls, the Power-Ups, the Vehicle Models, what else to know before the first Race and how a Derby, a Knockout and Autoball work.
- **German and English.**

## Download

[The latest release](https://github.com/bluepoke/Bumpolino/releases/latest) has the game for Windows as `bumpolino-windows.zip`. Unpack it and start `Bumpolino.exe`. Nothing has to be installed. Windows may warn at the first start, because the program is not signed.

## Controls

The menu asks for one thing after the other: the way to play, what the contest is like, who plays with which Vehicle, and at last what depends on the Players, such as the Teams in Autoball. It remembers everything, so whoever wants the same again only has to confirm. Every device can operate it. Only on the page of the Players everybody joins with the device they want to drive with, and from then on it is up to them. Two Players can share a keyboard.

| | Keyboard, left | Keyboard, right | Gamepad |
| --- | --- | --- | --- |
| Join, confirm | Space | Enter | A |
| Back | Esc | Backspace | B |
| Choose a name | Q | Right Shift | Y |
| Steer | A, D | Left, Right | Left stick |
| Accelerate | W | Up | Right trigger |
| Brake, reverse | S | Down | Left trigger |
| Handbrake, to drift | Space | Right Ctrl | X |
| Use a Power-Up | E | Enter | A |
| In a Balloon: go to another Vehicle | A, D | Left, Right | Left stick |
| In a Balloon: drop a tomato | E | Enter | A |
| Pause, or leave the Race, Derby, Knockout or Autoball | Esc | Esc | Start |

Whoever accelerates at the right moment of the traffic lights gets a Start Boost.

A gamepad rumbles when its Player crashes or hits something hard. The Preferences switch that off.

A pause stops everything only on a single PC. A network game goes on meanwhile.

## Play together

- **On the LAN:** choose the LAN game in the menu. After the choice of the Players one PC opens a game, and the others find it in their list. All meet in the Lobby, which shows who is there and what the contest will be like. The PC that opened the game chooses that from there, on the same pages as for a contest on one PC. Windows may ask whether the game may use the network. It needs UDP ports 7978 to 7986.
- **Over the internet:** the Internet game leads the same way to a list of its own. Games have a name and, if you like, a Join Code. They run on our own server, `bumpolino.schicht8.eu`. [Server/README.md](Server/README.md) explains how to set up another one. Start the game with `-server https://your.address` to use it.

All PCs and the Server need the same version of the game. The title screen shows it.

## Build it

You need Windows and [Unity](https://unity.com/download) 6000.7.1f1.

1. Clone this repository and add its folder in the Unity Hub.
2. Open the scene `Assets/Scenes/Title.unity` and press Play. `Menu.unity` leads straight to the menu.
3. For a version of its own, choose **File → Build Profiles → Windows → Build**. The whole folder also runs on a PC without Unity.

The tests are in **Window → General → Test Runner**. Those of the service for the internet run with `dotnet test Server/Manager.Tests`.

## Find your way around

| Folder | What is in it |
| --- | --- |
| `Assets/Scripts/Rules` | Laps, points and other rules, without Unity |
| `Assets/Scripts/Simulation` | Driving, collisions and everything that happens on a Track or in an Arena |
| `Assets/Scripts/Controls` | Devices, Players, Bots, the options of a game and everything it says |
| `Assets/Scripts/Presentation` | Cameras, effects, sounds, displays and menus |
| `Assets/Scripts/Networking` | Games on the LAN and over the internet |
| `Assets/Tests` | Edit Mode and Play Mode tests |
| `Server` | The service that runs games over the internet |

[GLOSSARY.md](GLOSSARY.md) explains the words that the game and its code use, and [docs/adr](docs/adr) why some things are the way they are.

## Licence

- **Code:** [MIT License](LICENSE)
- **Models, Tracks, textures, sounds and everything else to see or hear:** [CC BY-NC-SA 4.0](LICENSE-ASSETS.md)
- **Assets by others:** listed in [LICENSES.md](LICENSES.md), all of them CC0

Unity and its packages have their own terms.

© 2026 Peter Kossek
