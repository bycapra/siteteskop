# syntax=docker/dockerfile:1
# Build context: backend/   (docker compose -f docker-compose.full.yml build)

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Önce yalnızca proje dosyaları: restore katmanı kaynak kod değişince yeniden çalışmaz.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Siteteskop.Shared/Siteteskop.Shared.csproj src/Siteteskop.Shared/
COPY src/Modules/Identity/Siteteskop.Modules.Identity.csproj src/Modules/Identity/
COPY src/Modules/Sites/Siteteskop.Modules.Sites.csproj src/Modules/Sites/
COPY src/Modules/Dues/Siteteskop.Modules.Dues.csproj src/Modules/Dues/
COPY src/Modules/Treasury/Siteteskop.Modules.Treasury.csproj src/Modules/Treasury/
COPY src/Modules/Announcements/Siteteskop.Modules.Announcements.csproj src/Modules/Announcements/
COPY src/Modules/Maintenance/Siteteskop.Modules.Maintenance.csproj src/Modules/Maintenance/
COPY src/Modules/Reservations/Siteteskop.Modules.Reservations.csproj src/Modules/Reservations/
COPY src/Modules/WorkTasks/Siteteskop.Modules.WorkTasks.csproj src/Modules/WorkTasks/
COPY src/Modules/Documents/Siteteskop.Modules.Documents.csproj src/Modules/Documents/
COPY src/Modules/Governance/Siteteskop.Modules.Governance.csproj src/Modules/Governance/
COPY src/Siteteskop.Api/Siteteskop.Api.csproj src/Siteteskop.Api/
RUN dotnet restore src/Siteteskop.Api/Siteteskop.Api.csproj

COPY src/ src/
RUN dotnet publish src/Siteteskop.Api/Siteteskop.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
# aspnet imajı varsayılan olarak 8080 portunu dinler (ASPNETCORE_HTTP_PORTS=8080).
ENV ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /app .
# Yüklenen dosyalar (duyuru ekleri) için; compose bu klasöre kalıcı bir volume bağlar.
RUN mkdir -p /app/data/files && chown -R $APP_UID /app/data
ENV Storage__LocalPath=/app/data/files
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Siteteskop.Api.dll"]
