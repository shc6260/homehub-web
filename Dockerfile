FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore HomeHubWeb.slnx
RUN dotnet test HomeHubWeb.slnx -c Release --no-restore
RUN dotnet publish HomeHubWeb/HomeHubWeb.csproj -c Release --no-restore -o /publish
FROM scratch AS artifact
COPY --from=build /publish/wwwroot/ /
