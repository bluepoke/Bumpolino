# Netcode with GhostObjects on Unity 6000.7 LTS

Vehicles should respond to input immediately and still bump each other consistently on every PC. Each PC therefore has to predict the physics and correct it once the host has decided. We use Unity Netcode (`com.unity.netcode`, 7.3 or later) with GhostObjects on Unity 6000.7 LTS; one player's PC is the host, and there is no dedicated server.

## Considered Options

- **Netcode for GameObjects**: simpler, but simulates physics only on the host and has no rollback. Bumps would be delayed for everyone else.
- **Unity 6000.5 with direct ECS ghosts**: possible without upgrading Unity, but requires ECS and Unity Physics instead of regular GameObjects.

## Consequences

- The entire default physics scene is simulated again several times during corrections. A Track may therefore have at most 25 Loose Obstacles, and purely visual physics belongs in a separate physics scene.
- If the host leaves the game, the race ends.

## Confirmation

An early prototype had to show that this works, or the decision would have been replaced. It holds:

- Bumping was tested by hand on two PCs and approved (#2).
- 8 Vehicles drove into 25 Loose Obstacles at 150 ms latency and 5 % packet loss, in one run each with 2 and with 8 instances of the game on one fast PC (#10). All Loose Obstacles came to rest within 2 mm and 0.2 degrees of where the Host had them, also for an instance that joined late.
- Without rendering, a joined instance needed 5 to 7 ms per frame and less than 10.5 ms in 99 % of them. The Host needed less than 2.5 ms.
- While driving, each joined PC received about 25 kB/s, up to 35 kB/s in the busiest second. With seven joined PCs the Host sent about 160 kB/s. Packet headers come on top.
- The limit stays at 25. With 50 the frames took hardly longer, but no more of them moved at once, so that run doesn't prove that twice as many are safe. Slower PCs also need the headroom: at high latency they may already miss 60 frames per second.
