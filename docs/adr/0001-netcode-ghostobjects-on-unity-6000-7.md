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
- The Ball of Autoball is predicted like the Vehicles (#55). Two instances on one PC played it with 6 Vehicles, 3 on each, all driven by Bots as if they were Players, over a line with 5 % packet loss and a measured ping of 182 ms (75 ms of delay each way), in two runs of 170 s (#56). When corrected, the Ball was off by 1 mm in the median, 0.48 m in 99 % and 1.7 m at the most, and it is 4 m wide. After smoothing it was shown up to 0.8 m from where its speed would have taken it. More than 0.5 m happened 1 to 2 times a minute on the joined instance, and about once on the Host, where it is only the hits.
- At first Vehicles that squeezed the Ball shot it up to 60 m high, and in each instance in another direction, with corrections up to 5.5 m. Since then its speed is limited, above all upwards.
- An interpolated Ball would not jump, but on the joined PC it would be shown 13 steps behind the own Vehicle. Calculated from the same runs that is 1.7 m in the median and 5 m in 95 %, so nobody could aim at it.
- In these runs a frame of the joined instance took 12 ms in the median, 16 to 19 ms in 95 % and 25 to 37 ms in 99 %, and of the Host 3.3, 5 to 6 and 7 to 11 ms, without rendering. One to three Unity Editors were busy on the same PC. With 8 Vehicles it was 10 to 12 ms in the median and 20 ms in 95 % (#55), so two Vehicles less hardly help: at this ping the joined instance repeats 13 steps in every frame. The scenario of #10 took 7.6 and 10.3 ms there, so Autoball is more expensive, but these times are worse than on a PC that only plays.
- Six more such runs of 100 to 170 s while the same PC did nothing else (#66) took the joined instance 7.4 to 8.9 ms per frame in the median, 12 to 13 ms in 95 % and 14 to 15 ms in 99 %, and the Host 2.4, 3.6 and 4.2 to 4.8 ms. The Ball was corrected by 1 to 2 mm in the median, 0.3 to 0.4 m in 99 % and 3.4 m at the most. In three of them it was shown more than 0.5 m from where its speed would have taken it 1 to 3 times a minute on the joined instance, and about once on the Host. The prediction takes about three quarters of a frame there, and about a quarter of the prediction is that every Vehicle takes over the state of all of them again in each step.
- The limit stays at 25. With 50 the frames took hardly longer, but no more of them moved at once, so that run doesn't prove that twice as many are safe. Slower PCs also need the headroom: at high latency they may already miss 60 frames per second.
