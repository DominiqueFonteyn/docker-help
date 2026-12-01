# Stage 1: Build Angular frontend with Yarn
FROM node:24-alpine AS frontend-build
WORKDIR /frontend
COPY frontend/package.json frontend/yarn.lock ./
RUN yarn install --frozen-lockfile
COPY frontend/ ./
RUN yarn build

# Stage 2: Build ASP.NET Core 10 backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend-build
WORKDIR /src
COPY backend/DockerHelper.Api/DockerHelper.Api.csproj backend/DockerHelper.Api/
RUN dotnet restore backend/DockerHelper.Api/DockerHelper.Api.csproj
COPY backend/DockerHelper.Api/ backend/DockerHelper.Api/
RUN dotnet publish backend/DockerHelper.Api/DockerHelper.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

# Stage 3: Final runtime image serving both API and Angular SPA
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=backend-build /app/publish ./
COPY --from=frontend-build /frontend/dist/frontend/browser ./wwwroot
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "DockerHelper.Api.dll"]
