# Bumpolino

A cute arcade racing game set in a toy world, in which up to eight vehicles race and bump each other on compact tracks.

## Language

### Participants

**Player**:
A human who controls exactly one **Vehicle**. Several **Players** can share one **PC**.
_Avoid_: Client, user, participant

**Bot**:
A computer-controlled opponent that fills a free place in a **Race**, a **Derby**, a **Knockout** or **Autoball**. Each has a funny, old-fashioned name of its own, drawn anew for every contest, but kept for a whole **Cup**. In a network game it is in the language of the **Host** or the **Server**.
_Avoid_: AI, NPC, CPU

**Driver**:
The visible figure with a helmet sitting in the **Vehicle**. It is not the **Player**.
_Avoid_: Pilot, character, player

**PC**:
A computer with its screen, shared by one to four **Players**.
_Avoid_: Client, machine, station

**Host**:
The **PC** that opens a network game on the LAN and decides what happens in the **Race**, **Derby**, **Knockout** or **Autoball**. A game on the **Server** has none.
_Avoid_: Server

**Server**:
The computer on the internet that runs several network games at the same time and decides what happens in their contests. No **Player** sits at it.
_Avoid_: Host, cloud, backend

**Leader**:
The **PC** whose **Players** choose what is played and with which options, and start the contests from the **Lobby**. On the LAN that is the **Host**, and on the **Server** the one that came first of those who are there, or of those in the contest while there is one.
_Avoid_: Admin, owner, Host

**Player Marker**:
The fixed pair of colour and symbol that shows which **Player** or **Bot** controls a **Vehicle**.
_Avoid_: Skin, number, logo

**Player Name**:
What a **Player** wants to be called. It is optional; without one a **Player** goes by their number.
_Avoid_: Nickname, username, profile, account

**Lobby**:
Where the **Players** of all **PCs** in a network game come together before and between contests. It shows who is there and what the contest will be like, and everybody chooses their **Teams** for **Autoball** there.
_Avoid_: Waiting room

**Join Code**:
The short code that whoever creates a game on the **Server** can choose, so that only those who know it can join.
_Avoid_: Lobby ID, password

**Preferences**:
What a **PC** decides for itself whatever is played: music, sounds, language, resolution, **Graphics Quality**, screen shake, rumble and **Highlights**. They are not sent to the other **PCs**.
_Avoid_: Settings, options, configuration

**Graphics Quality**:
How much a **PC** draws: High, Medium or Low. Whatever a **Player** has to react to is seen on every level, and nothing drives differently.
_Avoid_: Quality level, detail level, graphics settings

### World

**Vehicle**:
What a **Player** or **Bot** drives in a **Race**, a **Derby**, a **Knockout** or **Autoball**.
_Avoid_: Car, kart

**Vehicle Model**:
One of the kinds of **Vehicle** to choose from: buggy, mini, pickup, sports car, **Bumper Car**, tractor, ice cream van or fire engine. They differ in shape and handling.
_Avoid_: Class, car type

**Bumper Car**:
The **Vehicle Model** with a rubber ring all around and a pole with lightning at its tip. It is electric, so it has no exhaust fumes. Slow, but it turns better than any other.
_Avoid_: Dodgem

**Track**:
A closed circuit that is completely visible in the **Full Track View**.
_Avoid_: Level, map, course

**Arena**:
An enclosed open space without a road, on which a **Derby** is driven or **Autoball** is played. It is no **Track**.
_Avoid_: Level, map, battle track

**Setting**:
The themed world of a **Track** or an **Arena**: race circuit, desert, beach, city, mountains, forest, pirate harbour, scrapyard, bumper car rink or stadium.
_Avoid_: Theme, environment, biome

### View

**Full Track View**:
The view zoomed out the furthest, in which the whole **Track** or **Arena** fits on the screen.
_Avoid_: Overview, wide shot

**Shared Zoom**:
The view of one **PC** that follows its own **Players** and always shows all of them with as much of the road ahead as they need to find their way. It swings to the side that the road leads to, and rises towards the **Full Track View** the further apart they are. **Players** who are out of a **Knockout** no longer count, and once all of them are, it follows the **Vehicles** that their **Balloons** hover in front of. In an **Arena** it shows what is all around each of them instead and does not swing. In **Autoball** it also always shows the **Ball**, and all of a **Goal** that is close.
_Avoid_: Follow camera, auto zoom

**Split Screen**:
The view of one **PC** that two **Players** can choose instead of the **Shared Zoom**: each of them has a **Half** with a camera that moves like the **Shared Zoom** but follows only them.
_Avoid_: Dual view, two-player mode

**Half**:
The left or the right part of the **Split Screen**, which belongs to one **Player** and shows what concerns only them. The two can be swapped on the last page of the menu or in the **Lobby**.
_Avoid_: Side, viewport, pane

**Chase View**:
The view of one **PC** that its only **Player** can choose instead of the **Shared Zoom** for a **Race** or a **Knockout**: the camera follows their **Vehicle** from behind and a little above and looks ahead to the horizon. Once they are out of a **Knockout**, the **Shared Zoom** takes over. Each **PC** chooses for itself, before the contest.
_Avoid_: Third-person view, pursuit camera, behind view

### Racing

**Race**:
A contest over a fixed number of laps on one **Track**. Only the one of **Bots** behind the title screen is endless.
_Avoid_: Match, game, round

**Derby**:
A contest of three minutes in an **Arena** in which **Bumps** and **Crashes** give points to whoever has caused them.
_Avoid_: Battle, bump mode, deathmatch

**Autoball**:
A contest of three minutes in the stadium, in which two **Teams** of **Vehicles** push the **Ball** into each other's **Goal**. After a draw the next **Goal** wins. There is no **Cup** of it.
_Avoid_: Football, soccer, car ball

**Team**:
One of the two groups of up to two **Vehicles** in **Autoball**, Stripes or Dots. A ring and a pennant with its colour and pattern show which one a **Vehicle** belongs to, beside its **Player Marker**. **Players** choose theirs on the last page of the menu or in the **Lobby**, and **Bots** fill up both.
_Avoid_: Side, squad

**Ball**:
What the **Vehicles** push around in **Autoball**, about as high as two of them. It is no **Obstacle**: to hit it or to be hit by it is neither a **Bump** nor a **Crash**. Stuck or lost, it comes back to the middle.
_Avoid_: Football

**Goal**:
What the **Ball** has to get into, and what a **Team** is given for it. It belongs to the one of the scoring **Team** who has touched the **Ball** last, and is an own **Goal** if nobody of them has lately.
_Avoid_: Net, score

**Knockout**:
A contest on a **Track** in which the last **Vehicle** of every lap is out. When all others have finished the lap, an ejector seat takes its **Driver** away, and the **Vehicle** is gone, which is no **Crash**. The last one left wins. If others are still in when the last chance after its finish is over, they are all out then, in their order. It needs at least two **Vehicles** and has one lap less than there are, no refuelling and no **Cup**. **Players** who are out go on in a **Balloon**. **Bots** are gone, and so is whoever has lost the connection.
_Avoid_: Elimination, last man standing

**Balloon**:
What a **Player** sits in after they are out of a **Knockout**. It hovers in front of a **Vehicle** that is still in, touches nothing, and drops a tomato every eight seconds, which makes the **Driver** whom it hits swear and the road slippery for a moment. That is no **Bump**.
_Avoid_: Ghost, spectator

**Cup**:
A series of **Races**, one on every **Track**, or of **Derbies**, one in every **Arena**, in which points for the position in each decide the overall winner.
_Avoid_: Tournament, championship, season

**Award**:
The funny title that every **Player** gets after a **Race**, a **Derby**, a **Knockout** or **Autoball**, or after the last one of a **Cup** for all of them, with the number it was given for. Each is given once, only several can be a Clean Driver. **Bots** get none.
_Avoid_: Prize, achievement, trophy

**Highlights**:
The best moments of a contest, up to three, shown again in slow motion at its end and before the results: first the **Goals** in **Autoball** and the last ejector seat in a **Knockout**, then the most violent **Crashes**, those with a **Player** before those of **Bots** only. Every PC shows what it has recorded itself.
_Avoid_: Replay, instant replay

**Checkpoint**:
An invisible mark across the **Track** that must be passed in the right order for a lap to count. A single one may be left out, but not two in a row. On the way back to a missed one it counts in either direction.
_Avoid_: Waypoint, gate

**Checkpoint Guide**:
What leads a **Player** back after they have missed two **Checkpoints** in a row: an arch over the second one with their **Player Marker** and an arrow above their **Vehicle**.
_Avoid_: Gate, portal

**Reset**:
Placing a fallen, overturned or stuck **Vehicle** back at the last **Checkpoint** it passed, facing the right way. **Checkpoints** that lie ahead again because the **Vehicle** has turned around are left out. In an **Arena** it leads to a free place nearby, facing the middle.
_Avoid_: Respawn

**Bridge**:
A part of the road that leads over another part of the same **Track**, with a ramp at either end and room to drive beneath. **Vehicles** that it hides show through as a silhouette in the colour of their **Player Marker**.
_Avoid_: Overpass, flyover

**Jump**:
A rise in the road that ends in a lip, from which **Vehicles** take off, with a gentle slope behind it to land on. Arrows on the road lead up to it.
_Avoid_: Kicker, launch pad

**Roof**:
What covers the road in an underpass or a tunnel. It turns transparent while a **Vehicle** is beneath it, and so does the mountain above a tunnel. Not in the **Chase View**, which looks from below.
_Avoid_: Ceiling, lid

**Sea**:
Water along one side of a **Track**. Its shallow edge is slippery, and whoever gets too deep is brought back by a **Reset**.
_Avoid_: Ocean, lake

**Pier**:
A part of the road on wooden posts that leads over the **Sea**, with railings on both sides. It is no **Bridge**, because no other part of the road passes beneath it.
_Avoid_: Jetty, boardwalk

**River**:
Water that winds through the land of a **Track** from its spring on. It is slippery and slows a **Vehicle** down, but nobody can get too deep into it.
_Avoid_: Stream, brook, creek

**Ford**:
Where the road leads through a **River**. The water is shallow there. It is no **Puddle**, which only lies on the road.
_Avoid_: Water crossing, passage

**Plank Bridge**:
A part of the road on wooden posts that leads over a **River**, with railings on both sides. It is no **Bridge**, because no other part of the road passes beneath it, and no **Pier**, because it does not lead over the **Sea**.
_Avoid_: Wooden bridge, footbridge

**Pit Lane**:
The section of a **Track** beside the road where **Vehicles** refuel. Walls separate it from the road and from the land.
_Avoid_: Petrol station, pit stop

**Refuelling Bay**:
One of the places in the **Pit Lane**, marked by a pump symbol painted on the ground, that a **Vehicle** has to be in to refuel, slowly or standing.
_Avoid_: Pit box, fuel pump, parking space

**Fuel Ring**:
The ring on the ground around the **Vehicle** of a **Player** that shows how full its tank is. The number on it is the position in the **Race**, and gives way to a blinking pump symbol in **Limp Mode**.
_Avoid_: Fuel gauge, halo

**Limp Mode**:
The state of a **Vehicle** with an empty tank, in which it can only drive slowly.
_Avoid_: Breakdown

**Racing Line**:
The path along the **Track** that **Bots** use for orientation.
_Avoid_: Path, Route

**Start Boost**:
The short burst of speed for a **Player** who accelerates at the right moment of the traffic-light start.
_Avoid_: Turbo start, turbo

**Pause Menu**:
What any **Player** can open during a **Race**, a **Derby**, a **Knockout** or **Autoball** to interrupt it. On a single **PC** everything stands still meanwhile, and it can be restarted. A network game goes on without input for the **Vehicles** of that **PC**, which can leave, and the **Leader** can end the **Race** for all.
_Avoid_: Break, options, in-game menu

### Collisions

**Bump**:
A collision between two **Vehicles**, stronger than a mere touch and weaker than a **Crash**, after which the **Driver** who was hit swears. Whoever drove into the other was not hit, but has caused it. When both drove into each other equally hard, both were hit and each has caused one.
_Avoid_: Collision, accident

**Crash**:
A violent impact with a **Vehicle** or **Obstacle** that triggers an **Ejection**. The other **Vehicle** has caused it. Nobody has if it was an **Obstacle**, or if the **Driver** was ejected by ramming the other **Vehicle**.
_Avoid_: Collision, accident

**Ejection**:
The sequence after a **Crash**: the **Driver** flies out through the windscreen, limp like a rag doll, tumbles over the ground, gets up, shakes their head, runs back and climbs in again.
_Avoid_: Exit, knockout

### On the track

**Obstacle**:
An object on the **Track** or in the **Arena** that **Vehicles** can collide with. It is either loose, fixed or moving.
_Avoid_: Object, barrier

**Route**:
The way that a moving **Obstacle** takes apart from the road, such as the rails of the tram or the way of a rock down the mountain. It crosses the road or follows it for a while.
_Avoid_: Path, rail line

**Loose Obstacle**:
A small **Obstacle** that can be pushed away and stays where it lands for the rest of the **Race**, **Derby** or **Knockout**.
_Avoid_: Decoration, prop

**Cannonball**:
A moving **Obstacle** that a fort fires at the road, over and over in the same rhythm and at the same place. It only hits whoever is where it lands.
_Avoid_: Bullet, bomb, projectile

**Landing Mark**:
The red ring and the growing shadow on the road that show where a **Cannonball** is about to land. Nothing collides with it.
_Avoid_: Target, crosshair

**Puddle**:
A wet place on the road that is slippery and slows a **Vehicle** down a little. It is not an **Obstacle**, because nothing collides with it. In the rain a **Track** has a few more of them, and an **Arena** has some too.
_Avoid_: Water, wet patch

**Weather**:
Whether the sun shines, it rains or it is night during a **Race**, a **Derby**, a **Knockout** or **Autoball**. It is an option like the number of laps, can be drawn at random, and does not change before the end. In the rain **Vehicles** have less grip. The night is only for the eye: it is bright, and **Vehicles** drive as in the sun. In an **Arena** with a roof it never rains.
_Avoid_: Time of day, condition

**Scenery**:
What stands around a **Track** or an **Arena** to make its **Setting** come alive, such as grandstands, buildings and trucks. **Vehicles** cannot drive through it, but it is too far from the road or outside the **Arena**, so it is no **Obstacle**.
_Avoid_: Decoration, prop

**Spectators**:
The people around the bumper car rink, who cheer at **Bumps** and more at **Crashes**, and those in the stands of the stadium, who cheer at **Goals** and a little at **Crashes**. Many of those wear the colour of a **Team**. They are only for the eye and the ear, and every PC has its own.
_Avoid_: Audience, fans

**Tyre Mark**:
What the tyres of a **Vehicle** leave behind: rubber where it drifts on the road, and a rut where it drives on the grass, on sand or on a road without asphalt. Paved ground takes no ruts. It changes nothing about how others drive.
_Avoid_: Skid mark, track

**Power-Up**:
A single-use ability from a **Power-Up Crate**. A **Vehicle** carries at most one.
_Avoid_: Item, bonus, extra

**Power-Up Crate**:
Floats above the road and contains a **Power-Up**. Whoever drives through it takes it, and a short time later there is a new one at a random place on the road. There is only one at a time on a **Track**, and three all over an **Arena**. It is not an **Obstacle**, because nothing collides with it.
_Avoid_: Item box

**Turbo**:
A **Power-Up** that makes the **Vehicle** faster for a moment.
_Avoid_: Boost, nitro

**Oil Slick**:
A **Power-Up** that leaves a slippery patch behind the **Vehicle**. Whoever drives into it loses control for a moment, and it dries up after a while.
_Avoid_: Puddle, oil spill

**Shield**:
A **Power-Up** that protects the **Vehicle** from **Bumps**, **Crashes** and the **Power-Ups** of others for a short time.
_Avoid_: Armour, force field

**Giant Car**:
A **Power-Up** that makes the **Vehicle** larger and heavier for a short time, so that its **Bumps** are harder.
_Avoid_: Mega car, growth

**Jump Spring**:
A **Power-Up** that lets the **Vehicle** hop over whatever is in the way. It can only be used on the ground.
_Avoid_: Jump, trampoline

**Boxing Glove**:
A **Power-Up** that pushes the nearest **Vehicle** in front off its line, whatever its position in the **Race**, which counts as a **Bump** that its user has caused. As long as nobody is within reach, or a wall is in between, it is kept.
_Avoid_: Fist

**Magnet**:
A **Power-Up** that pulls the **Vehicle** up to the nearest one in front for a short time and lets go just before they touch. It does nothing to the one in front, so a **Shield** does not help against it. As long as nobody is within reach, it is kept.
_Avoid_: Tractor beam, grappling hook

**Bee Swarm**:
A **Power-Up** whose bees fly to whoever is first, or in a **Derby** to whoever has the most **Points**, and make the **Driver** wave both arms and steer restlessly for a while. A **Shield** keeps them away and a **Scare Horn** chases them off. Whoever is first keeps it, and so does everybody else while other bees are still on their way. It is never a **Bump**.
_Avoid_: Bees, wasps, homing missile

**Scare Horn**:
A **Power-Up** that pushes everybody close by away and gives them such a fright that they take the foot off the accelerator for a moment. It also chases away the bees of a **Bee Swarm**. It is never a **Bump**.
_Avoid_: Horn, shock wave

**Swap**:
A **Power-Up** that lets the **Vehicle** and the one one position ahead swap places. Each goes on with the direction and the speed of the other and has got as far, but keeps its own fuel and **Power-Up**. As long as nobody is ahead, the other one is more than 40 m away or has a **Shield**, or one of them lacks a **Driver**, the ground or room, it is kept. It is only found in a **Race** or a **Knockout**. It is never a **Bump**.
_Avoid_: Exchange, teleport, switch
