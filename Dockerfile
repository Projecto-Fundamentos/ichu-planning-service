FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY FiveSmartFarmCreators.Ichu.Platform/FiveSmartFarmCreators.Ichu.Platform.csproj FiveSmartFarmCreators.Ichu.Platform/
RUN dotnet restore FiveSmartFarmCreators.Ichu.Platform/FiveSmartFarmCreators.Ichu.Platform.csproj
COPY . .
RUN dotnet publish FiveSmartFarmCreators.Ichu.Platform/FiveSmartFarmCreators.Ichu.Platform.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "FiveSmartFarmCreators.Ichu.Platform.dll"]
