# Netcode with GhostObjects on Unity 6000.7 LTS

Vehicles should respond to input immediately and still bump each other consistently on every PC. Each PC therefore has to predict the physics and correct it once the host has decided. We use Unity Netcode (`com.unity.netcode`, 7.3 or later) with GhostObjects on Unity 6000.7 LTS; one player's PC is the host, and there is no dedicated server.

## Considered Options

- **Netcode for GameObjects**: simpler, but simulates physics only on the host and has no rollback. Bumps would be delayed for everyone else.
- **Unity 6000.5 with direct ECS ghosts**: possible without upgrading Unity, but requires ECS and Unity Physics instead of regular GameObjects.

## Consequences

- The entire default physics scene is simulated again several times during corrections. The number of loose obstacles must stay limited, and purely visual physics belongs in a separate physics scene.
- If the host leaves the game, the race ends.
- An early prototype must show that bumping feels good over the network. If it fails, this decision will be replaced.
