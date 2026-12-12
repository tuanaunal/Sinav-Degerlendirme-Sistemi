# Sınav Değerlendirme Sistemi API (ASP.NET Core 8)
# Derleme bağlamı depo köküdür (global.json, Sds.sln): docker build -f backend/Sds.Api/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS derleme
WORKDIR /kaynak
COPY global.json ./
COPY backend/Sds.Api/Sds.Api.csproj backend/Sds.Api/
RUN dotnet restore backend/Sds.Api/Sds.Api.csproj
COPY backend/Sds.Api/ backend/Sds.Api/
RUN dotnet publish backend/Sds.Api/Sds.Api.csproj -c Release -o /yayin --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS calisma
WORKDIR /uygulama
# Türkçe tarih / sayı biçimleri ve Windows-1254 optik dosyaları için tam ICU
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    ASPNETCORE_HTTP_PORTS=8080 \
    TZ=Europe/Istanbul
# Yedekleme için PostgreSQL 16 istemci araçları (pg_dump / pg_restore sunucu sürümüyle aynı ana sürüm olmalı);
# fonts-liberation: PDF raporlarındaki resmî yazı tipi (Times New Roman ile aynı ölçülerde Liberation Serif)
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates curl     && install -d /usr/share/postgresql-common/pgdg     && curl -fsSL -o /usr/share/postgresql-common/pgdg/apt.postgresql.org.asc https://www.postgresql.org/media/keys/ACCC4CF8.asc     && echo "deb [signed-by=/usr/share/postgresql-common/pgdg/apt.postgresql.org.asc] https://apt.postgresql.org/pub/repos/apt bookworm-pgdg main"        > /etc/apt/sources.list.d/pgdg.list     && apt-get update && apt-get install -y --no-install-recommends postgresql-client-16 fonts-liberation     && apt-get purge -y curl && apt-get autoremove -y && rm -rf /var/lib/apt/lists/*     && mkdir -p /yedekler && chown app /yedekler
ENV Yedekleme__Klasor=/yedekler
COPY --from=derleme /yayin .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Sds.Api.dll"]
