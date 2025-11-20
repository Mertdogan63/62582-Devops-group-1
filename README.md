# DevopsGroup1ProjectBackend
[![CI/CD Pipeline](https://github.com/SMan0103/62582-Devops-group-1/actions/workflows/Test_Build_Backend.yml/badge.svg)](https://github.com/SMan0103/62582-Devops-group-1/actions)

<!-- Alternative: shields.io badge (works well and can be useful if you want branch parameter or a fallback) -->
[![CI/CD Pipeline Shields](https://img.shields.io/github/actions/workflow/status/SMan0103/62582-Devops-group-1/Test_Build_Backend.yml?branch=main)](https://github.com/SMan0103/62582-Devops-group-1/actions)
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
- Highlightly Football API key

### Configuration
Set up your API credentials in `appsettings.json` or environment variables:
```json
{
  "API_FOOTBALL_KEY": "your-api-key-here",
  "API_URL": "football-highlights-api.p.rapidapi.com"
}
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
- System.Text.Json for JSON serialization
- HttpClient for external API calls
- Highlightly Football API

## License
[Your License Here]

## Contributing
[Your Contributing Guidelines Here]
