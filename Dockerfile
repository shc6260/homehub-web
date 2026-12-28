FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore HomeHubWeb.slnx
RUN dotnet test HomeHubWeb.slnx -c Release --no-restore
RUN dotnet publish HomeHubWeb/HomeHubWeb.csproj -c Release --no-restore -o /publish
# Give each scoped CSS bundle a content-specific URL before serving static files.
WORKDIR /publish/wwwroot
RUN hash=$(sha256sum HomeHubWeb.styles.css | cut -d ' ' -f 1) && \
    test -n "$hash" && grep -q 'href="HomeHubWeb.styles.css"' index.html && \
    for file in HomeHubWeb.styles.css*; do cp "$file" "HomeHubWeb.$hash.${file#HomeHubWeb.}" || exit 1; done && \
    sed "s/HomeHubWeb\.styles\.css/HomeHubWeb.$hash.styles.css/g" index.html > index.tmp && mv index.tmp index.html && \
    rm -f index.html.gz index.html.br
FROM scratch AS artifact
COPY --from=build /publish/wwwroot/ /
