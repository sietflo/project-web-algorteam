
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src


COPY ["server/server.csproj", "server/"]
RUN dotnet restore "server/server.csproj"


COPY . .
WORKDIR "/src/server"
RUN dotnet publish "server.csproj" -c Release -o /app/publish /p:UseAppHost=false


RUN dotnet tool install --global dotnet-ef --version 10.*
ENV PATH="$PATH:/root/.dotnet/tools"
RUN ConnectionStrings__DefaultConnection="Host=localhost;Database=dummy" dotnet ef migrations bundle --project server.csproj --context AppDbContext --configuration Release --output /app/publish/efbundle --self-contained -r linux-x64


FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .

ENTRYPOINT ["/bin/sh", "-c", "./efbundle --connection \"$ConnectionStrings__DefaultConnection\" && dotnet server.dll"]