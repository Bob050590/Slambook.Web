FROM node:22.23.3-bookworm-slim AS web-build
WORKDIR /source/web
ENV NEXT_TELEMETRY_DISABLED=1
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.402-noble AS api-build
WORKDIR /source
COPY global.json ./
COPY api/Slambook.Api/Slambook.Api.csproj api/Slambook.Api/packages.lock.json api/Slambook.Api/
RUN dotnet restore api/Slambook.Api --locked-mode
COPY api/Slambook.Api/ api/Slambook.Api/
RUN dotnet publish api/Slambook.Api --no-restore -c Release -o /publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.13-noble AS runtime
WORKDIR /app
COPY --from=web-build /usr/local/bin/node /usr/local/bin/node
COPY --from=web-build --chown=app:app /source/web/.next/standalone/ /app/web/
COPY --from=web-build --chown=app:app /source/web/.next/static/ /app/web/.next/static/
COPY --from=api-build --chown=app:app /publish/ /app/api/
COPY --chown=app:app deploy/start.mjs /app/start.mjs
ENV NODE_ENV=production NEXT_TELEMETRY_DISABLED=1 ASPNETCORE_ENVIRONMENT=Staging \
    ASPNETCORE_URLS=http://127.0.0.1:5100 SLAMBOOK_API_URL=http://127.0.0.1:5100 \
    DataProtection__PersistToDatabase=true HOSTNAME=0.0.0.0 PORT=3000
USER app
EXPOSE 3000
CMD ["node", "/app/start.mjs"]
