# Servidor MCP do Viralt (feature 013). Contexto de build: ./backend
#   docker compose build viralt-mcp
#   docker build -f Viralt.Mcp/Dockerfile backend   (a partir da raiz do repositório)
# Só copia os projetos de que o MCP depende (Viralt.Mcp → Viralt.DTO): mudanças na API, no domínio
# ou na infra não invalidam o cache desta imagem. Se o Viralt.Mcp passar a referenciar outro projeto,
# acrescente o .csproj ao restore e a pasta ao COPY abaixo.
# O .dockerignore de backend/ já exclui bin/, obj/, .env e afins.

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["Viralt.DTO/Viralt.DTO.csproj", "Viralt.DTO/"]
COPY ["Viralt.Mcp/Viralt.Mcp.csproj", "Viralt.Mcp/"]
RUN dotnet restore "Viralt.Mcp/Viralt.Mcp.csproj"
COPY ["Viralt.DTO/", "Viralt.DTO/"]
COPY ["Viralt.Mcp/", "Viralt.Mcp/"]
WORKDIR "/src/Viralt.Mcp"
RUN dotnet build "Viralt.Mcp.csproj" -c Release -o /app/build --no-restore

FROM build AS publish
RUN dotnet publish "Viralt.Mcp.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=publish /app/publish .
# Usuário não root das imagens .NET 8 (`app`, UID 1654 = $APP_UID); no cluster: runAsUser 1654.
USER $APP_UID
ENTRYPOINT ["dotnet", "Viralt.Mcp.dll"]
