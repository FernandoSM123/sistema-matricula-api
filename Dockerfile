# Imagen de la API para publicarla (SPEC-16-despliegue). Solo se usa para el despliegue en Render y la prueba de humo
# de la CI: el desarrollo y las pruebas no usan Docker.

# --- Compilación: la API publicada y el EF bundle que aplica las migraciones ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Primero los proyectos, para que la restauración quede en caché mientras no cambien los paquetes.
COPY Directory.Build.props .editorconfig ./
COPY src/Matricula.Domain/Matricula.Domain.csproj src/Matricula.Domain/
COPY src/Matricula.Application/Matricula.Application.csproj src/Matricula.Application/
COPY src/Matricula.Infrastructure/Matricula.Infrastructure.csproj src/Matricula.Infrastructure/
COPY src/Matricula.Api/Matricula.Api.csproj src/Matricula.Api/
# Con el runtime de Linux: el bundle se compila autocontenido para linux-x64.
RUN dotnet restore src/Matricula.Api/Matricula.Api.csproj --runtime linux-x64

COPY src/ src/
RUN dotnet publish src/Matricula.Api/Matricula.Api.csproj -c Release -o /app/publish --no-restore

# docs/arquitectura.md §5: en producción, las migraciones se aplican con un bundle, nunca con EnsureCreated.
RUN dotnet tool install --global dotnet-ef --version 10.0.16
ENV PATH="${PATH}:/root/.dotnet/tools"
RUN dotnet ef migrations bundle \
        --project src/Matricula.Infrastructure \
        --startup-project src/Matricula.Api \
        --configuration Release \
        --runtime linux-x64 \
        --self-contained \
        --output /app/efbundle

# --- Imagen final: solo el runtime de ASP.NET Core, con el usuario sin privilegios de la imagen ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
COPY --from=build /app/efbundle .
USER $APP_UID
EXPOSE 8080

# Primero las migraciones pendientes; si fallan, la API no arranca y Render conserva la versión anterior.
ENTRYPOINT ["/bin/sh", "-c", "./efbundle --connection \"$ConnectionStrings__Matricula\" && exec dotnet Matricula.Api.dll"]
