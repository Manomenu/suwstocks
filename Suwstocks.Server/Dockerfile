FROM mcr.microsoft.com/dotnet/sdk:10.0.401-alpine3.23 AS build
WORKDIR /src
COPY .editorconfig global.json nuget.config Directory.Build.props Directory.Build.rsp Directory.Packages.props ./
COPY Suwstocks.Ontology/Suwstocks.Ontology.csproj Suwstocks.Ontology/packages.lock.json Suwstocks.Ontology/
COPY Suwstocks.Server/Suwstocks.Server.csproj Suwstocks.Server/packages.lock.json Suwstocks.Server/
RUN dotnet restore Suwstocks.Server/Suwstocks.Server.csproj --locked-mode
COPY Suwstocks.Ontology/ Suwstocks.Ontology/
COPY Suwstocks.Server/ Suwstocks.Server/
RUN dotnet publish Suwstocks.Server/Suwstocks.Server.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0.12-alpine3.23
RUN apk add --no-cache tzdata && mkdir -p /var/lib/suwstocks/work-log && chown app:app /var/lib/suwstocks/work-log
WORKDIR /app
COPY --from=build /out ./
ENV ASPNETCORE_URLS=http://+:6370 WorkLog__Folder=/var/lib/suwstocks/work-log
USER app
EXPOSE 6370
ENTRYPOINT ["dotnet", "Suwstocks.Server.dll"]
