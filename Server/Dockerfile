# To be built from the root of the repository, after the game was built into Server/game. See README.md.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Assets/Scripts/Rules/ShortText.cs Assets/Scripts/Rules/GameName.cs Assets/Scripts/Rules/PlayerName.cs Assets/Scripts/Rules/JoinCode.cs Assets/Scripts/Rules/
COPY Server/Manager Server/Manager
RUN dotnet publish Server/Manager -c Release -o /manager

FROM mcr.microsoft.com/dotnet/aspnet:10.0
COPY --from=build /manager /manager
COPY Server/game /game
RUN chmod -R a+rX /game && chmod a+x /game/Bumpolino.x86_64
USER app
WORKDIR /manager
EXPOSE 8080/tcp 7979-7986/udp
ENTRYPOINT ["dotnet", "Bumpolino.Manager.dll"]
