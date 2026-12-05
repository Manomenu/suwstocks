FROM mcr.microsoft.com/dotnet/sdk:10.0.401-alpine3.23 AS build
WORKDIR /src
COPY .editorconfig global.json nuget.config Directory.Build.props Directory.Build.rsp Directory.Packages.props ./
COPY Suwstocks.Twins/Suwstocks.Twins.csproj Suwstocks.Twins/packages.lock.json Suwstocks.Twins/
RUN dotnet restore Suwstocks.Twins/Suwstocks.Twins.csproj --locked-mode
COPY Suwstocks.Twins/ Suwstocks.Twins/
RUN dotnet publish Suwstocks.Twins/Suwstocks.Twins.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0.12-alpine3.23
WORKDIR /app
COPY --from=build /out ./
ENV Twin__Url=http://+:6770
USER app
EXPOSE 6770
ENTRYPOINT ["dotnet", "Suwstocks.Twins.dll"]
