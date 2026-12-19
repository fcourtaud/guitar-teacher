# Lot 21: the depot of the contributor sessions. Built on the server from this folder:
#   docker compose build depot
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY GuitarTeacher.Depot.csproj ./
RUN dotnet restore GuitarTeacher.Depot.csproj
COPY *.cs ./
RUN dotnet publish GuitarTeacher.Depot.csproj -c Release -o /out --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out ./
# The image's non-root user « app », uid 1654 (owner of /recus on the host).
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080 \
    DEPOT_CODES=/etc/depot/codes.txt \
    DEPOT_FOLDER=/recus \
    DOTNET_gcServer=0
EXPOSE 8080
ENTRYPOINT ["dotnet", "GuitarTeacher.Depot.dll"]
