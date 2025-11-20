# DevopsGroup1ProjectBackend
[![CI/CD Pipeline](https://github.com/SMan0103/62582-Devops-group-1/actions/workflows/Test_Build_Backend.yml/badge.svg)](https://github.com/SMan0103/62582-Devops-group-1/actions)

## Football API Backend

A .NET 8.0 backend service that provides comprehensive football player statistics, league information, and transfer history data using the Highlightly Football API.

## Features

### Player APIs
- **Basic Player Stats** (`GET /api/{id}`)
  - Player profile information
  - Current club details
  - Market value
  
- **Player with Club Logo** (`GET /api/{id}/with-logo`)
  - Extended player information
  - Current club logo
  
- **Player Statistics** (`GET /api/{id}/statistics`)
  - Detailed performance statistics
  - League information with logos
  
- **Player Transfer History** (`GET /api/{id}/transfer-history`) ⭐ NEW
  - Complete transfer history from earliest to newest
  - Club names and logos for both source and destination clubs
  - Transfer fees and market values
  - Transfer types (Transfer, Loan, Free transfer, etc.)
  - Chronologically sorted

### League APIs
- League information
- League standings
- League statistics

### Club APIs
- Club information
- Club logos
- Club statistics

## Getting Started

### Prerequisites
- .NET 8.0 SDK
- PostgreSQL 16 (or Docker for running PostgreSQL in a container)
- Highlightly Football API key
- Entity Framework Core tools (install with `dotnet tool install --global dotnet-ef`)

### Configuration
Set up your API credentials in `appsettings.json` or environment variables:
```json
{
  "API_FOOTBALL_KEY": "your-api-key-here",
  "API_URL": "football-highlights-api.p.rapidapi.com"
}
```

> **Note:** There is a single `.env` file in the repository root. Docker Compose consumes it automatically, and `dotnet run` loads it even when executed inside the `backend/` folder, so you never need duplicate environment files.

### Database Setup

The application uses PostgreSQL as its database.

#### Option 1: Using Docker Compose (Recommended)
The docker-compose.yaml includes both the backend and PostgreSQL database. This containerised PostgreSQL instance is the **single source of truth** for the application data; even when you run `dotnet build/run` locally, the API connects to the same container via the published `localhost:5432` port.

```bash
# Start both PostgreSQL and API services
docker-compose up -d

# Or start just PostgreSQL
docker-compose up -d db

# Or start just the API
docker-compose up -d api

# Verify services are running
docker-compose ps
```

#### Option 2: Using Local PostgreSQL
Not recommended—keeping the Docker container running avoids confusing Rider/EF with multiple servers on the same port. If you really need a local install, stop it whenever you want to work against the Docker DB so port `5432` stays free.

#### Database Configuration
The `.env` file defines `dbPassword` and `dbPort`, and the backend builds its connection string dynamically from those values. When the API runs inside Docker it targets the `db` service on the internal network; when you run `dotnet run` on the host it targets `localhost:<dbPort>` (default 5432). Adjusting `dbPort` automatically updates the Compose port binding and the host-mode connection string, so every workflow keeps hitting the same Dockerised Postgres instance.

```bash
# host-mode development: run containers and then start the API locally
docker compose up -d db     # exposes db on localhost:${dbPort:-5432}
cd backend && dotnet run    # connects via dbPassword/dbPort from .env
```

If you need different credentials or hosts, edit `.env` (and restart the containers) so every workflow picks up the same values.

Default connection settings:
- Host: localhost
- Port: value of `dbPort` in `.env` (defaults to 5432)
- Database: football_db
- Username: postgres
- Password: (configured in `.env` file)

#### Running Migrations
After starting the database, create and apply migrations:

```bash
cd backend

# Create initial migration
dotnet ef migrations add InitialCreate

# Update database
dotnet ef database update
```

If you don't have the EF Core tools installed globally:
```bash
dotnet tool install --global dotnet-ef
```

### Running the Application
```bash
cd backend
dotnet restore
dotnet build
dotnet run
```

The API will be available at `http://localhost:5000` (or as configured).

## Documentation

- [Transfer History API Documentation](./TRANSFER_HISTORY_API.md) - Detailed documentation for the new transfer history endpoint
- [Transfer History Example](./examples/transfer-history-example.html) - Interactive HTML example showing how to display transfer history

## Example Usage

### Get Player Transfer History
```bash
curl -X GET "http://localhost:5000/api/33481/transfer-history"
```

Response:
```json
{
  "playerId": 33481,
  "playerName": "Ivan Perišić",
  "transfers": [
    {
      "season": "2019/2020",
      "transferDate": "2019-08-05",
      "type": "Transfer",
      "fee": "€5.00M",
      "marketValue": "€25.00M",
      "fromClub": {
        "name": "FC Bayern München",
        "logo": "https://example.com/logos/team/27.png",
        "id": "27"
      },
      "toClub": {
        "name": "Inter Milan",
        "logo": "https://example.com/logos/team/505.png",
        "id": "505"
      }
    }
  ]
}
```

## Project Structure
```
backend/
├── src/
│   ├── api/
│   │   ├── controllers/     # API endpoints
│   │   ├── models/          # Domain models
│   │   └── services/        # Business logic
│   ├── db/
│   │   └── models/          # DTOs for external APIs
│   └── test/
│       └── integration/     # Integration tests
├── examples/                # Example implementations
├── Program.cs
└── appsettings.json
```

## API Reference

### Player Endpoints
| Endpoint | Method | Description |
|----------|--------|-------------|
| `/api/{id}` | GET | Get basic player statistics |
| `/api/{id}/with-logo` | GET | Get player with current club logo |
| `/api/{id}/statistics` | GET | Get detailed player statistics |
| `/api/{id}/transfer-history` | GET | Get complete transfer history with club logos |

## Technologies Used
- ASP.NET Core 8.0
- C# 12
- Entity Framework Core 8.0
- PostgreSQL 16
- Npgsql (PostgreSQL provider for EF Core)
- System.Text.Json for JSON serialization
- HttpClient for external API calls
- Highlightly Football API

## License
[Your License Here]

## Contributing
[Your Contributing Guidelines Here]
