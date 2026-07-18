# FinPulse - Real-Time Portfolio Tracker & Sentiment Dashboard

FinPulse is a personal finance dashboard that aggregates assets (stocks, crypto), monitors portfolio metrics (ROI, CAGR, asset allocation, volatility), and runs background sentiment analysis on live financial RSS feeds.

---

## 1. System Architecture

Below is the system architecture diagram representing the ingestion, processing, and visualization layers.

```mermaid
graph TD
    %% Frontend Layer
    subgraph Frontend [React Client]
        SPA[React App - Vite]
        RC[Recharts/Chart.js]
        RQ[React Query - TanStack]
    end

    %% API Gateway / Load Balancer
    LB[Load Balancer / ECS Fargate]

    %% Backend Services
    subgraph Backend [.NET 8 Services]
        API[FinPulse.Api]
        Worker[FinPulse.Worker]
        MT[MassTransit Bus]
    end

    %% Infrastructure & Caching
    subgraph Cache_Queue [Infrastructure & Caching]
        Redis[(Redis Cache)]
    end

    %% Database Layer
    subgraph Storage [Database Layer]
        PG[(PostgreSQL Database)]
    end

    %% External Services
    subgraph External [External Services]
        AV[Alpha Vantage API]
        CG[CoinGecko API]
        RSS[Financial RSS Feeds]
    end

    %% Connections
    SPA <-->|HTTP| LB
    LB <--> API
    API <-->|Read/Write| PG
    API <-->|Cache Read/Write| Redis
    API <-->|Publish Events| MT
    Worker <-->|Consume Events| MT
    
    Worker -->|Ingest / Process| PG
    Worker -->|Fetch Prices| AV
    Worker -->|Fetch Crypto| CG
    Worker -->|Fetch Feeds| RSS
    Worker -->|Update Cache| Redis
```

---

## 2. Tech Stack
* **Frontend**: React, TypeScript, Vite, Recharts, Vanilla CSS.
* **Backend**: C# .NET 8 (Web API & Hosted Background Services).
* **Caching**: StackExchange.Redis.
* **Asynchronous Queue**: MassTransit (with InMemory fallback for local developer runs, configured to toggle to AWS SQS).
* **Database**: PostgreSQL (with quarterly table partitioning for time-series prices, CTE/Window functions for calculations).

---

## 3. Login Credentials

To access the dashboard, you can:
1. **Sign Up**: Click the **Sign Up** toggle on the login screen to register any email and password. A default portfolio is automatically created for new users.
2. **Demo Account** (Pre-seeded):
   * **Email**: `admin@finpulse.com`
   * **Password**: `password123`

---

## 4. How to Run Locally

1. **Prerequisites**: Ensure you have **Docker Desktop** running, and **.NET 8 SDK** and **NodeJS** installed.
2. **Launch Stack**: Run the startup shell script:
   ```bash
   ./start.sh
   ```
   This script will:
   * Launch PostgreSQL and Redis via Docker Compose.
   * Start the C# Web API and Worker service.
   * Start the Vite React frontend.
3. **Explore Dashboard**: Open [http://localhost:5173/](http://localhost:5173/) in your web browser.
4. **API docs**: Open [http://localhost:5249/swagger/index.html](http://localhost:5249/swagger/index.html) to explore Swagger API endpoints.
