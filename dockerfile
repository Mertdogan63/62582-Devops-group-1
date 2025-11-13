# Use the official .NET 8 SDK image for building
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy csproj and restore dependencies
# The project file is in the build context as `backend.csproj` (fix typo)
# Copy the project file from the backend subfolder into the image
# The csproj is located at `backend/backend.csproj` in the build context
COPY backend/backend.csproj .
RUN dotnet restore

# Copy the rest of the source code
COPY . .

# Build the application
RUN dotnet build -c Release -o /app/build

# Publish the application
FROM build AS publish
RUN dotnet publish -c Release -o /app/publish

# Use the official .NET 8 runtime image for running
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

# Copy the published application
COPY --from=publish /app/publish .

# Note: .env file is NOT copied in production/CI/CD
# Set environment variables via docker-compose or deployment platform instead
# For local development with .env, mount it as a volume

# Expose port 5000 for the API
EXPOSE 5000

# Set environment variables
ENV ASPNETCORE_URLS=http://+:5000
ENV ASPNETCORE_ENVIRONMENT=Production

# Run the application
ENTRYPOINT ["dotnet", "backend.dll"]
