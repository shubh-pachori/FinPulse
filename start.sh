#!/bin/bash

# FinPulse Start Script

echo "=================================================="
echo " Starting FinPulse Stack"
echo "=================================================="

# 1. Start Infrastructure Services
echo "Starting PostgreSQL, Redis, and LocalStack via Docker Compose..."
docker compose up -d

echo "Waiting for services to spin up..."
sleep 5

# 2. Start Backend API
echo "Starting FinPulse.Api in the background..."
dotnet run --project src/FinPulse.Api/FinPulse.Api.csproj --urls "http://localhost:5249" > api.log 2>&1 &
API_PID=$!
echo "API running with PID: $API_PID (Logs: api.log)"

# 3. Start Backend Worker
echo "Starting FinPulse.Worker in the background..."
dotnet run --project src/FinPulse.Worker/FinPulse.Worker.csproj > worker.log 2>&1 &
WORKER_PID=$!
echo "Worker running with PID: $WORKER_PID (Logs: worker.log)"

# 4. Start Frontend
echo "Starting React Frontend (Vite)..."
cd src/finpulse-frontend
npm run dev

# Trap exit signals to kill background dotnet processes
trap "echo 'Stopping background tasks...'; kill $API_PID; kill $WORKER_PID; exit" INT TERM
