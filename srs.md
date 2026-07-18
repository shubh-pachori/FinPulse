# Software Requirements Specification (SRS) - FinPulse

FinPulse is a real-time portfolio tracker and financial sentiment dashboard. It enables users to aggregate stock and cryptocurrency assets, track key portfolio metrics (ROI, CAGR, volatility, allocation), and monitor real-time sentiment analysis from financial RSS feeds.

---

## 1. System Architecture

The following diagram illustrates the high-level architecture of the FinPulse platform, showing the flow of data from ingestion to database storage and frontend presentation.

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
        SQS[[AWS SQS Queue]]
    end

    %% Database Layer
    subgraph Storage [Database Layer]
        PG[(PostgreSQL Database)]
        Part1[(Partition 2026-Q1)]
        Part2[(Partition 2026-Q2)]
    end

    %% External Services
    subgraph External [External Services]
        AV[Alpha Vantage API]
        CG[CoinGecko API]
        RSS[Financial RSS Feeds]
        SM[AWS Secrets Manager]
    end

    %% Connections
    SPA <-->|HTTP / WebSockets| LB
    LB <--> API
    API <-->|Read/Write| PG
    API <-->|Cache Read/Write| Redis
    API <-->|Publish Events| MT
    Worker <-->|Consume Events| MT
    MT <--> SQS
    
    Worker -->|Ingest / Process| PG
    Worker -->|Fetch Prices| AV
    Worker -->|Fetch Crypto| CG
    Worker -->|Fetch Feeds| RSS
    Worker -->|Update Cache| Redis
    
    API -.->|Retrieve Keys| SM
    Worker -.->|Retrieve Keys| SM

    PG --> Part1
    PG --> Part2
```

---

## 2. Functional Requirements

### 2.1 Asset Aggregation & Portfolio Tracking
* **Multi-Asset Support**: Users can add Stock assets (e.g., AAPL, MSFT) and Cryptocurrency assets (e.g., BTC, ETH).
* **Portfolio Metrics**:
  * **Current Value & ROI**: Live valuation based on latest ingested prices, calculating return on investment (ROI).
  * **CAGR (Compound Annual Growth Rate)**: Calculated across user-held assets based on acquisition date and current price.
  * **Asset Allocation**: Dynamic pie/doughnut visualization of portfolio balance split by asset type and individual assets.
  * **Historical Performance**: Area/Line charts showing net-worth progress over time.
  * **Candlestick Charts**: Candlestick representation of historical price ticks for selected assets.

### 2.2 Data Ingestion & Background Services
* **Price Ingestion Worker**: A C# `BackgroundService` that runs periodically to fetch stock prices (Alpha Vantage) and crypto prices (CoinGecko).
* **Hot-Data Caching**: Ingested prices are cached in Redis to prevent excessive calls to external APIs. Ticker price queries first check Redis before hitting database or API.
* **RSS Sentiment Analyzer Worker**: Parses financial RSS feeds (e.g., Yahoo Finance, MarketWatch), extracts titles/summaries, performs simple rule-based sentiment scoring (positive/negative/neutral), and saves sentiment data.
* **Asynchronous Portfolio Rebalancing**: When a transaction is added, or during daily price updates, MassTransit publishes a `CalculatePortfolioBalanceEvent` to AWS SQS. The worker consumes this event and computes historical daily balances asynchronously.

---

## 3. Database Schema & Time-Series Modeling

To handle millions of price ticks efficiently, PostgreSQL table partitioning will be used. The `historical_prices` table is partitioned by range on the `timestamp` column (e.g., quarterly partitions).

```sql
-- Core Tables
CREATE TABLE users (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    email VARCHAR(255) UNIQUE NOT NULL,
    password_hash VARCHAR(255) NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE portfolios (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID REFERENCES users(id) ON DELETE CASCADE,
    name VARCHAR(100) NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE assets (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    portfolio_id UUID REFERENCES portfolios(id) ON DELETE CASCADE,
    ticker VARCHAR(20) NOT NULL,
    asset_type VARCHAR(10) NOT NULL, -- 'Stock' or 'Crypto'
    quantity NUMERIC(18, 8) NOT NULL,
    average_buy_price NUMERIC(18, 4) NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(portfolio_id, ticker)
);

CREATE TABLE transactions (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    portfolio_id UUID REFERENCES portfolios(id) ON DELETE CASCADE,
    ticker VARCHAR(20) NOT NULL,
    transaction_type VARCHAR(10) NOT NULL, -- 'Buy' or 'Sell'
    quantity NUMERIC(18, 8) NOT NULL,
    price_per_unit NUMERIC(18, 4) NOT NULL,
    transaction_date TIMESTAMP WITH TIME ZONE NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

-- Time-Series Price Ticks (Partitioned)
CREATE TABLE historical_prices (
    id UUID NOT NULL,
    ticker VARCHAR(20) NOT NULL,
    price NUMERIC(18, 4) NOT NULL,
    timestamp TIMESTAMP WITH TIME ZONE NOT NULL,
    PRIMARY KEY (ticker, timestamp)
) PARTITION BY RANGE (timestamp);

-- Example Partitions
CREATE TABLE historical_prices_y2026_q1 PARTITION OF historical_prices
    FOR VALUES FROM ('2026-01-01 00:00:00+00') TO ('2026-04-01 00:00:00+00');

CREATE TABLE historical_prices_y2026_q2 PARTITION OF historical_prices
    FOR VALUES FROM ('2026-04-01 00:00:00+00') TO ('2026-07-01 00:00:00+00');

CREATE TABLE historical_prices_y2026_q3 PARTITION OF historical_prices
    FOR VALUES FROM ('2026-07-01 00:00:00+00') TO ('2026-10-01 00:00:00+00');

-- Portfolio Balances (Stores calculated daily balances for graphing)
CREATE TABLE daily_portfolio_balances (
    portfolio_id UUID REFERENCES portfolios(id) ON DELETE CASCADE,
    balance_date DATE NOT NULL,
    balance_amount NUMERIC(18, 4) NOT NULL,
    PRIMARY KEY (portfolio_id, balance_date)
);

-- RSS Sentiment Feed
CREATE TABLE rss_feeds (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    feed_url VARCHAR(500) NOT NULL UNIQUE,
    source_name VARCHAR(100) NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE sentiment_articles (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    feed_id UUID REFERENCES rss_feeds(id) ON DELETE CASCADE,
    title VARCHAR(500) NOT NULL,
    article_url VARCHAR(1000) NOT NULL UNIQUE,
    published_date TIMESTAMP WITH TIME ZONE NOT NULL,
    sentiment_score NUMERIC(3, 2) NOT NULL, -- Range: -1.0 (Neg) to 1.0 (Pos)
    sentiment_label VARCHAR(10) NOT NULL,    -- 'Positive', 'Negative', 'Neutral'
    summary TEXT,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);
```

---

## 4. Advanced Financial SQL Analytics

For complex statistics, we leverage window functions and CTEs directly in PostgreSQL:

### 4.1 Volatility Calculation
Using standard deviation over the rolling daily log returns of the portfolio balance:
```sql
WITH daily_returns AS (
    SELECT 
        portfolio_id,
        balance_date,
        balance_amount,
        LAG(balance_amount) OVER (PARTITION BY portfolio_id ORDER BY balance_date) AS prev_balance,
        (balance_amount - LAG(balance_amount) OVER (PARTITION BY portfolio_id ORDER BY balance_date)) / 
            NULLIF(LAG(balance_amount) OVER (PARTITION BY portfolio_id ORDER BY balance_date), 0) AS daily_return
    FROM daily_portfolio_balances
)
SELECT 
    portfolio_id,
    STDDEV(daily_return) AS portfolio_volatility
FROM daily_returns
GROUP BY portfolio_id;
```

### 4.2 Rolling 30-Day Returns
```sql
WITH daily_ranks AS (
    SELECT 
        portfolio_id,
        balance_date,
        balance_amount,
        LAG(balance_amount, 30) OVER (PARTITION BY portfolio_id ORDER BY balance_date) AS balance_30_days_ago
    FROM daily_portfolio_balances
)
SELECT 
    portfolio_id,
    balance_date,
    balance_amount,
    balance_30_days_ago,
    CASE 
        WHEN balance_30_days_ago IS NULL OR balance_30_days_ago = 0 THEN NULL
        ELSE ((balance_amount - balance_30_days_ago) / balance_30_days_ago) * 100
    END AS rolling_30_day_return_percent
FROM daily_ranks
ORDER BY balance_date DESC;
```
