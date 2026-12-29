# The Server

Runs games over the internet. A small service (`Manager`) keeps the list of games and starts one process of the game for each of them. PCs ask it for the list over HTTPS through Traefik. The Races themselves use UDP, directly to the container.

## Needed once

- A DNS record of type A for `bumpolino.schicht8.eu` that points directly to the Server.
- UDP ports 7979 to 7986 open in the firewall, one for each game.
- The module "Linux Dedicated Server Build Support" for the Unity version of this project (Unity Hub → Installs → Add modules).
- About half a core of a fast processor and 350 MB of memory for each game: at least four cores and 3 GB for eight games with 8 Vehicles each.

## Build

[The latest release](https://github.com/bluepoke/Bumpolino/releases/latest) has this package ready as `bumpolino-server.tar.gz`. With it, only step 3 is left.

1. In Unity: **Bumpolino → Build for the Server**. The game ends up in `Server/game`.
2. Pack what Docker needs, in the root of the repository:

   ```
   tar -czf Builds/bumpolino-server.tar.gz --exclude=bin --exclude=obj --exclude="*_BackUpThisFolder*" -C Server Dockerfile -C .. Server/Manager Server/game Assets/Scripts/Rules LICENSE LICENSE-ASSETS.md LICENSES.md
   ```

3. In Portainer: **Images → Build a new image → Upload**. Name `bumpolino-server:latest`, the file from step 2. It has the Dockerfile at the top, where Portainer looks for it.

With Docker at hand, `docker build -t bumpolino-server -f Server/Dockerfile .` does the same as steps 2 and 3.

## Install

In Portainer: **Stacks → Add stack**, and paste `compose.yaml`. Set these variables if your Traefik differs:

| Variable | Default | What it is |
| --- | --- | --- |
| `TRAEFIK_NETWORK` | `traefik` | The Docker network that Traefik is in |
| `TRAEFIK_ENTRYPOINT` | `websecure` | Its entry point for HTTPS |
| `TRAEFIK_CERTRESOLVER` | `letsencrypt` | What gets the certificates |
| `DOMAIN` | `bumpolino.schicht8.eu` | The address that the game asks |
| `MOST_GAMES_PER_ADDRESS` | `2` | How many games one internet connection can have open |

`https://bumpolino.schicht8.eu/games` then shows the version and an empty list. The address without `/games` leads to the project on GitHub.

## Update

Every PC needs the same version of the game as the Server. Upload the package of the new release, or raise the version in Unity (Project Settings → Player → Version) and build one. Then choose **Update the stack**. That ends all running games. Then give the new version of the game to everybody.

## Look after it

- The log of the container shows when games are created and end, when PCs join and leave, and how a game has crashed. It never shows a Join Code.
- After each Race it also shows the lowest rate of the simulation. It has to stay close to 60 steps per second. If it doesn't with all games running, lower `MOST_GAMES`.
- `MOST_GAMES` and the number of ports belong together. The menu shows at most 8 games.

## Try it without the Server

The service also starts the Windows version of the game. It needs a `version.txt` with the version beside it.

```powershell
$env:GAME_PATH = "C:\path\to\Bumpolino.exe"; $env:ASPNETCORE_URLS = "http://localhost:8080"; dotnet run --project Server/Manager
```

Start the game with `-server http://localhost:8080` to use it. `dotnet test Server/Manager.Tests` runs the tests of the service.
