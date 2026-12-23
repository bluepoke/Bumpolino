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
- With 8 Vehicles and 25 Loose Obstacles at 150 ms latency and 5 % packet loss, all Loose Obstacles came to rest within 1 mm of each other on both PCs. A joined PC needed 5.5 ms per frame (99 % of frames below 8 ms) and received 18 kB/s, up to 34 kB/s in the busiest second (#10).
- 50 Loose Obstacles worked too (99 % of frames below 9.5 ms). The limit stays at 25 because this was measured without rendering on a fast PC, and slower ones need the headroom.
