FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY HogwartsMiddleware/HogwartsMiddleware.csproj HogwartsMiddleware/
RUN dotnet restore HogwartsMiddleware/HogwartsMiddleware.csproj
COPY . .
RUN dotnet publish HogwartsMiddleware/HogwartsMiddleware.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "HogwartsMiddleware.dll"]
