# Docker-Helper

This tool helps developers write, understand, and validate Docker scripts (`Dockerfile`).

## Intent

Docker-Helper was built as an example app to learn about Docker, Angular, and PostgreSQL. It is not a production-ready app.

## Tech Stack

- **Frontend:** Angular (Yarn) + Tailwind CSS
- **Backend:** ASP.NET Core 10 Web API
- **Database:** PostgreSQL (Docker)
- **Deployment:** Docker / Docker Compose

## Running with Docker Compose

```bash
docker compose up --build
```

Then open http://localhost:8080.

## Running Locally (Development)

### Backend

```bash
dotnet run --project backend/DockerHelper.Api/DockerHelper.Api.csproj
```

The API listens on `http://localhost:5100`.

### Frontend

```bash
cd frontend
yarn install
yarn start
```

Then open http://localhost:4200 (API requests to `/api` are proxied to `http://localhost:5100`).

## Running Tests

- Backend: `dotnet test backend`
- Frontend: `cd frontend && yarn test --watch=false`
