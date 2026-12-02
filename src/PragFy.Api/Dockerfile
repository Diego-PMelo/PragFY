# Imagem da API do PragFy. Contexto do build: a raiz do repositório.
#   docker build -f src/PragFy.Api/Dockerfile -t pragfy-api .
# Na edição Pessoal, quem constrói e sobe é o deploy/pessoal/compose.yaml.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Restaura antes de copiar o código, para o Docker reaproveitar a camada dos pacotes
COPY nuget.config Directory.Build.props ./
COPY src/PragFy.Api/PragFy.Api.csproj src/PragFy.Api/
COPY src/PragFy.Domain/PragFy.Domain.csproj src/PragFy.Domain/
COPY src/PragFy.Infrastructure/PragFy.Infrastructure.csproj src/PragFy.Infrastructure/
COPY src/PragFy.ServiceDefaults/PragFy.ServiceDefaults.csproj src/PragFy.ServiceDefaults/
RUN dotnet restore src/PragFy.Api/PragFy.Api.csproj

COPY src/PragFy.Api/ src/PragFy.Api/
COPY src/PragFy.Domain/ src/PragFy.Domain/
COPY src/PragFy.Infrastructure/ src/PragFy.Infrastructure/
COPY src/PragFy.ServiceDefaults/ src/PragFy.ServiceDefaults/
RUN dotnet publish src/PragFy.Api/PragFy.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# curl só para o healthcheck do Compose
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    TZ=America/Sao_Paulo
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "PragFy.Api.dll"]
