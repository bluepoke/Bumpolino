# Netcode with GhostObjects on Unity 6000.7 LTS

Vehicles should respond to input immediately and still bump each other consistently on every PC. Each PC therefore has to predict the physics and correct it once the host has decided. We use Unity Netcode (`com.unity.netcode`, 7.3 or later) with GhostObjects on Unity 6000.7 LTS; on the LAN one player's PC is the host. Over the internet a dedicated server takes its part, with one process of the game for each network game (#24).

## Considered Options

- **Netcode for GameObjects**: simpler, but simulates physics only on the host and has no rollback. Bumps would be delayed for everyone else.
- **Unity Relay for the internet**: needs no server of our own, but Unity's online services and an account there, and the game would still end with the host.
- **Several games in one process on the server**: would save memory, but Netcode and the physics scene exist only once in each process, and a crash would end all games.
- **Unity 6000.5 with direct ECS ghosts**: possible without upgrading Unity, but requires ECS and Unity Physics instead of regular GameObjects.

## Consequences

- The entire default physics scene is simulated again several times during corrections. A Track may therefore have at most 25 Loose Obstacles, and purely visual physics belongs in a separate physics scene.
- If the host leaves a game on the LAN, the race ends. On the server it goes on, and another PC takes the lead.
- The game has to be built twice from the same source, for the PCs and for the server. Different versions refuse each other.

## Confirmation

An early prototype had to show that this works, or the decision would have been replaced. It holds:

- Bumping was tested by hand on two PCs and approved (#2).
- 8 Vehicles drove into 25 Loose Obstacles at 150 ms latency and 5 % packet loss, in one run each with 2 and with 8 instances of the game on one fast PC (#10). All Loose Obstacles came to rest within 2 mm and 0.2 degrees of where the Host had them, also for an instance that joined late.
- Without rendering, a joined instance needed 5 to 7 ms per frame and less than 10.5 ms in 99 % of them. The Host needed less than 2.5 ms.
- While driving, each joined PC received about 25 kB/s, up to 35 kB/s in the busiest second. With seven joined PCs the Host sent about 160 kB/s. Packet headers come on top.
- The Linux server ran eight games at once with 8 Vehicles each, limited to four threads of a fast PC (#24). Together they took about three of them and 2.5 GB. Most Races kept 60 steps per second throughout, and the others fell below for a moment.
- The real server ran eight games at once with one PC, seven Bots and 8 Vehicles each (#24). Measured on the PCs, every game kept about 60 steps per second, with never less than 59 over four seconds.
- The limit stays at 25. With 50 the frames took hardly longer, but no more of them moved at once, so that run doesn't prove that twice as many are safe. Slower PCs also need the headroom: at high latency they may already miss 60 frames per second.
