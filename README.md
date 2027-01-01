# AI Support Desk API

ASP.NET Core 8.0 Web API for the AI-powered support ticket system PoC.

## Prerequisites

- .NET 8.0 SDK
- PostgreSQL 15+
- API Key for authentication (set via environment variable)

## Environment Variables

The following environment variables are required:

```bash
# API Authentication
DEV_API_KEY=your-secret-api-key-here

# Database Connection (optional - defaults provided)
POSTGRES_HOST=localhost
POSTGRES_PORT=5432
POSTGRES_DB=supportdesk
POSTGRES_USER=postgres
POSTGRES_PASSWORD=postgres

# Or use full connection string
POSTGRES_CONNECTION_STRING=Host=localhost;Port=5432;Database=supportdesk;Username=postgres;Password=postgres

# Agent Service URL
AGENT_BASE_URL=http://localhost:8000
```

## Project Structure

```
src/Api/
├── Controllers/          # API endpoints
│   ├── AgentController.cs
│   ├── HealthController.cs
│   └── TicketsController.cs
├── Data/                 # Database context
│   └── SupportDeskDbContext.cs
├── DTOs/                 # Data Transfer Objects
│   ├── AgentDTOs.cs
│   ├── CommonDTOs.cs
│   └── TicketDTOs.cs
├── Entities/             # Database models
│   ├── AgentLog.cs
│   ├── Ticket.cs
│   └── User.cs
├── Middleware/           # Custom middleware
│   └── ApiKeyAuthenticationMiddleware.cs
├── Validators/           # FluentValidation validators
│   ├── AgentTurnRequestValidator.cs
│   ├── CreateTicketRequestValidator.cs
│   └── UpdateTicketStatusRequestValidator.cs
├── Migrations/           # EF Core migrations (generated)
├── Api.csproj            # Project file
├── appsettings.json      # Configuration
└── Program.cs            # Application entry point
```

## Getting Started

### 1. Install Dependencies

```bash
cd src/Api
dotnet restore
```

### 2. Set Environment Variables

**Windows (PowerShell):**
```powershell
$env:DEV_API_KEY="dev-secret-key-12345"
$env:AGENT_BASE_URL="http://localhost:8000"
```

**Windows (Command Prompt):**
```cmd
set DEV_API_KEY=dev-secret-key-12345
set AGENT_BASE_URL=http://localhost:8000
```

**Linux/macOS:**
```bash
export DEV_API_KEY=dev-secret-key-12345
export AGENT_BASE_URL=http://localhost:8000
```

### 3. Set Up Database

Ensure PostgreSQL is running and create the database:

```sql
CREATE DATABASE supportdesk;
```

### 4. Run Database Migrations

```bash
cd src/Api
dotnet ef migrations add InitialCreate
dotnet ef database update
```

This will:
- Create the database schema
- Create tables: Users, Tickets, AgentLogs
- Seed a demo user (ID: `00000000-0000-0000-0000-000000000001`, Email: `demo@example.com`)

### 5. Run the API

```bash
cd src/Api
dotnet run
```

The API will start on `http://localhost:5000` (HTTP) and `https://localhost:5001` (HTTPS).

### 6. Access Swagger UI

Navigate to: `http://localhost:5000/`

The Swagger UI provides interactive API documentation and testing.

## API Endpoints

### Health Check
- `GET /health` - Health check endpoint (no authentication required)

### Tickets
All ticket endpoints require `X-Api-Key` header.

- `POST /api/v1/tickets` - Create a new ticket
- `GET /api/v1/tickets/{id}` - Get ticket by ID
- `GET /api/v1/tickets` - List tickets (supports filtering and pagination)
- `PATCH /api/v1/tickets/{id}/status` - Update ticket status

### Agent
All agent endpoints require `X-Api-Key` header.

- `POST /api/v1/agent/turns` - Send a message to the AI agent
- `GET /api/v1/agent/logs/{conversationId}` - Get agent logs for a conversation

## Data Models

### Ticket Status Values
- `Open`
- `InProgress`
- `Resolved`
- `Closed`

### Ticket Priority Values
- `Low`
- `Medium`
- `High`
- `Critical`

### Error Codes
- `VALIDATION_ERROR` - Request validation failed
- `NOT_FOUND` - Resource not found
- `AUTH_ERROR` - Authentication failed
- `AGENT_UNAVAILABLE` - Agent service unavailable
- `TOOL_EXECUTION_FAILED` - Internal server error

## Example Requests

### Create Ticket

```bash
curl -X POST http://localhost:5000/api/v1/tickets \
  -H "Content-Type: application/json" \
  -H "X-Api-Key: dev-secret-key-12345" \
  -d '{
    "title": "Cannot access dashboard",
    "description": "Getting 403 error when trying to access the main dashboard",
    "status": "Open",
    "priority": "High",
    "userId": "00000000-0000-0000-0000-000000000001"
  }'
```

### Get Tickets

```bash
curl http://localhost:5000/api/v1/tickets?status=Open&page=1&pageSize=20 \
  -H "X-Api-Key: dev-secret-key-12345"
```

### Agent Turn

```bash
curl -X POST http://localhost:5000/api/v1/agent/turns \
  -H "Content-Type: application/json" \
  -H "X-Api-Key: dev-secret-key-12345" \
  -d '{
    "message": "Show me my open tickets",
    "conversationId": "550e8400-e29b-41d4-a716-446655440000",
    "userId": "00000000-0000-0000-0000-000000000001"
  }'
```

## Development

### Add New Migration

After modifying entity models:

```bash
cd src/Api
dotnet ef migrations add MigrationName
dotnet ef database update
```

### Run Tests

```bash
dotnet test
```

## Database Schema

### Users Table
- `Id` (GUID, PK)
- `Name` (string, max 200)
- `Email` (string, max 200, unique)
- `Role` (string, max 50)
- `CreatedAt` (datetime)

### Tickets Table
- `Id` (GUID, PK)
- `Title` (string, max 200)
- `Description` (string, max 4000)
- `Status` (string, max 50)
- `Priority` (string, max 50)
- `UserId` (GUID, FK to Users)
- `CreatedAt` (datetime)
- `UpdatedAt` (datetime)

### AgentLogs Table
- `Id` (GUID, PK)
- `ConversationId` (GUID, indexed)
- `ToolName` (string, max 100)
- `Arguments` (string, JSON)
- `Result` (string, JSON)
- `CreatedAt` (datetime)

## Troubleshooting

### Cannot connect to database
- Ensure PostgreSQL is running
- Verify connection string in `appsettings.json` or environment variables
- Check database exists: `psql -U postgres -c "SELECT 1 FROM pg_database WHERE datname='supportdesk'"`

### Authentication errors
- Ensure `DEV_API_KEY` environment variable is set
- Include `X-Api-Key` header in all API requests (except `/health`)

### Agent service unavailable
- Ensure the Python agent service is running on the configured `AGENT_BASE_URL`
- Check agent service logs for errors

## Production Considerations

This is a PoC/MVP implementation. For production:

1. Use proper secret management (Azure Key Vault, AWS Secrets Manager, etc.)
2. Implement proper authentication/authorization (JWT, OAuth2)
3. Add rate limiting
4. Add comprehensive logging and monitoring
5. Configure HTTPS only
6. Add database connection pooling configuration
7. Implement proper error handling and retry policies
8. Add unit and integration tests
9. Configure CORS properly for specific origins
10. Add database indexes for performance

## License

MIT
