# One image: the API, the built Angular app and the embedding model.
FROM node:24-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web .
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
# Project files first: package restore is cached until a dependency changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/MyTurn.Core/*.csproj src/MyTurn.Core/
COPY src/MyTurn.Api/*.csproj src/MyTurn.Api/
RUN dotnet restore src/MyTurn.Api
COPY src src
RUN dotnet publish src/MyTurn.Api -c Release -o /out --no-restore
RUN cd /out && Ask__ModelFolder=/models dotnet MyTurn.Api.dll get-model

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN mkdir -p /keys && chown $APP_UID /keys
COPY --from=build /models /models
COPY --from=build /out .
COPY --from=web /web/dist/web/browser wwwroot
ENV Ask__ModelFolder=/models Keys__Folder=/keys
USER $APP_UID
ENTRYPOINT ["dotnet", "MyTurn.Api.dll"]
