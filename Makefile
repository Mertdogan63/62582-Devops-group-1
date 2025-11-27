.PHONY: run build test clean restore watch

# Run the backend application
run:
	dotnet run --project backend

# Build the solution
build:
	dotnet build

# Run tests
test:
	dotnet test

# Clean build artifacts
clean:
	dotnet clean

# Restore dependencies
restore:
	dotnet restore

# Run with hot reload
watch:
	dotnet watch --project backend

# Run in production mode
run-prod:
	dotnet run --project backend --configuration Release
